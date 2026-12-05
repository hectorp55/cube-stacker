import Foundation
import StoreKit
import UIKit

// Native side of the "Remove Ads" in-app purchase, using StoreKit 2.
// C# (RemoveAdsPurchase.cs) calls the @_cdecl functions at the bottom through DllImport("__Internal")
// and polls the status getters, the same way TrackingAuthorization works.

// Values must match RemoveAdsPurchase.Result in C#
private enum StoreResult: Int32 {
    case none = 0
    case busy = 1
    case purchased = 2
    case cancelled = 3
    case failed = 4
    case pending = 5         // Waiting on Ask to Buy or a payment issue, it may still go through later
    case restored = 6
    case nothingToRestore = 7
}

private final class RemoveAdsStore: @unchecked Sendable {
    static let shared = RemoveAdsStore()

    private let lock = NSLock()
    private var productId = ""
    private var product: Product?
    private var updatesTask: Task<Void, Never>?

    private var _owned = false
    private var _entitlementChecked = false
    private var _result = StoreResult.none

    var owned: Bool { lock.lock(); defer { lock.unlock() }; return _owned }
    var entitlementChecked: Bool { lock.lock(); defer { lock.unlock() }; return _entitlementChecked }
    var result: StoreResult { lock.lock(); defer { lock.unlock() }; return _result }
    var currentProduct: Product? { lock.lock(); defer { lock.unlock() }; return product }
    var displayPrice: String? { currentProduct?.displayPrice }

    private func setOwned(_ value: Bool) { lock.lock(); _owned = value; lock.unlock() }
    private func setResult(_ value: StoreResult) { lock.lock(); _result = value; lock.unlock() }
    private func setChecked() { lock.lock(); _entitlementChecked = true; lock.unlock() }

    func start(productId: String) {
        lock.lock()
        let alreadyStarted = updatesTask != nil
        self.productId = productId
        lock.unlock()
        if alreadyStarted { return }

        // Purchases made outside the app (another device, Ask to Buy approval, refunds)
        // arrive here. Apple expects this listener to run for the app's whole life.
        updatesTask = Task.detached { [weak self] in
            for await update in Transaction.updates {
                await self?.handle(update)
            }
        }

        Task {
            await refreshEntitlement()
            setChecked()
            await loadProduct()
        }
    }

    func buy() {
        if result == .busy { return }
        setResult(.busy)

        Task {
            if currentProduct == nil { await loadProduct() }
            guard let product = currentProduct else {
                setResult(.failed)
                return
            }

            do {
                switch try await product.purchase() {
                case .success(let verification):
                    if case .verified(let transaction) = verification {
                        setOwned(transaction.revocationDate == nil)
                        await transaction.finish()
                        setResult(.purchased)
                    } else {
                        setResult(.failed)
                    }
                case .userCancelled:
                    setResult(.cancelled)
                case .pending:
                    setResult(.pending)
                @unknown default:
                    setResult(.failed)
                }
            } catch {
                NSLog("[RemoveAdsStore] Purchase failed: \(error)")
                setResult(.failed)
            }
        }
    }

    func restore() {
        if result == .busy { return }
        setResult(.busy)

        Task {
            do {
                // Asks the App Store for this Apple ID's purchases (may prompt the player to sign in)
                try await AppStore.sync()
            } catch {
                // Cancelled sign-in or no network. Still check what's already on the device.
                NSLog("[RemoveAdsStore] AppStore.sync failed: \(error)")
            }
            await refreshEntitlement()
            setResult(owned ? .restored : .nothingToRestore)
        }
    }

    func clearResult() {
        lock.lock()
        if _result != .busy { _result = .none }
        lock.unlock()
    }

    private func loadProduct() async {
        do {
            let products = try await Product.products(for: [productId])
            lock.lock(); product = products.first; lock.unlock()
            if products.isEmpty {
                NSLog("[RemoveAdsStore] No product found for id \(productId). Check App Store Connect.")
            }
        } catch {
            NSLog("[RemoveAdsStore] Loading product failed: \(error)")
        }
    }

    private func refreshEntitlement() async {
        var hasIt = false
        for await entitlement in Transaction.currentEntitlements {
            if case .verified(let transaction) = entitlement,
               transaction.productID == productId,
               transaction.revocationDate == nil {
                hasIt = true
            }
        }
        setOwned(hasIt)
    }

    private func handle(_ update: VerificationResult<Transaction>) async {
        guard case .verified(let transaction) = update else { return }
        if transaction.productID == productId {
            // A refund sets revocationDate, which takes the purchase away again
            setOwned(transaction.revocationDate == nil)
        }
        await transaction.finish()
    }
}

// ===========================================================
// C functions called from C#
// ===========================================================

@_cdecl("_RemoveAdsStart")
public func _RemoveAdsStart(_ productId: UnsafePointer<CChar>?) {
    guard let productId = productId else { return }
    RemoveAdsStore.shared.start(productId: String(cString: productId))
}

@_cdecl("_RemoveAdsBuy")
public func _RemoveAdsBuy() {
    RemoveAdsStore.shared.buy()
}

@_cdecl("_RemoveAdsRestore")
public func _RemoveAdsRestore() {
    RemoveAdsStore.shared.restore()
}

@_cdecl("_RemoveAdsIsOwned")
public func _RemoveAdsIsOwned() -> Int32 {
    return RemoveAdsStore.shared.owned ? 1 : 0
}

@_cdecl("_RemoveAdsIsEntitlementChecked")
public func _RemoveAdsIsEntitlementChecked() -> Int32 {
    return RemoveAdsStore.shared.entitlementChecked ? 1 : 0
}

@_cdecl("_RemoveAdsResult")
public func _RemoveAdsResult() -> Int32 {
    return RemoveAdsStore.shared.result.rawValue
}

@_cdecl("_RemoveAdsClearResult")
public func _RemoveAdsClearResult() {
    RemoveAdsStore.shared.clearResult()
}

// Localized price, like "$1.99". Empty until the product has loaded.
// The string is malloc'd because Unity frees returned strings itself.
@_cdecl("_RemoveAdsPrice")
public func _RemoveAdsPrice() -> UnsafeMutablePointer<CChar>? {
    return strdup(RemoveAdsStore.shared.displayPrice ?? "")
}

// Shows a simple iOS alert with an OK button, used to tell the player how a restore went
@_cdecl("_RemoveAdsShowAlert")
public func _RemoveAdsShowAlert(_ title: UnsafePointer<CChar>?, _ message: UnsafePointer<CChar>?) {
    let titleText = title.map { String(cString: $0) } ?? ""
    let messageText = message.map { String(cString: $0) } ?? ""

    DispatchQueue.main.async {
        let window = UIApplication.shared.connectedScenes
            .compactMap { $0 as? UIWindowScene }
            .flatMap { $0.windows }
            .first { $0.isKeyWindow }
        guard var top = window?.rootViewController else { return }
        while let presented = top.presentedViewController { top = presented }

        let alert = UIAlertController(title: titleText, message: messageText, preferredStyle: .alert)
        alert.addAction(UIAlertAction(title: "OK", style: .default))
        top.present(alert, animated: true)
    }
}
