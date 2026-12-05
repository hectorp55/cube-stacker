using System;
using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

// The "Remove Ads" in-app purchase (non-consumable). Once bought or restored, AdsManager stops showing ads.
// It starts itself when the game launches, so it doesn't need to be placed in a scene.
// On an iOS device it talks to the App Store through Plugins/iOS/RemoveAdsStore.swift.
// In the editor, buying succeeds right away so the flow can be tried without a device.
public class RemoveAdsPurchase : MonoBehaviour
{
    // Must match the product ID created in App Store Connect
    public const string PRODUCT_ID = "sockgames.blockstacker.removeads";

    // Values must match StoreResult in RemoveAdsStore.swift
    public enum Result
    {
        None = 0,
        Busy = 1,
        Purchased = 2,
        Cancelled = 3,
        Failed = 4,
        Pending = 5,
        Restored = 6,
        NothingToRestore = 7,
    }

    // Seconds AdsManager waits at launch for the App Store to say whether ads were already bought
    // (for example after a reinstall), before it starts the ads SDK anyway
    public const float MAX_ENTITLEMENT_WAIT_SECONDS = 3f;

    // Fires when ads get turned off (purchase, restore, or bought on another device) or back on (refund)
    public static event Action<bool> OnOwnedChanged;

    // Fires when a Buy or Restore finishes, so the UI can tell the player what happened
    public static event Action<Result> OnResult;

    // True once the player owns Remove Ads. Saved on the device, so it's known straight away at launch.
    public static bool IsOwned => Save.GetIntProperty(SaveProperties.RemoveAdsOwned) == 1;

    // True once the App Store has answered whether the player owns it (always true in the editor)
    public static bool IsEntitlementChecked
    {
        get
        {
#if UNITY_IOS && !UNITY_EDITOR
            return _RemoveAdsIsEntitlementChecked() == 1;
#else
            return true;
#endif
        }
    }

    // True while a Buy or Restore is waiting on the App Store
    public static bool IsBusy { get; private set; }

#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")] private static extern void _RemoveAdsStart(string productId);
    [DllImport("__Internal")] private static extern void _RemoveAdsBuy();
    [DllImport("__Internal")] private static extern void _RemoveAdsRestore();
    [DllImport("__Internal")] private static extern int _RemoveAdsIsOwned();
    [DllImport("__Internal")] private static extern int _RemoveAdsIsEntitlementChecked();
    [DllImport("__Internal")] private static extern int _RemoveAdsResult();
    [DllImport("__Internal")] private static extern void _RemoveAdsClearResult();
    [DllImport("__Internal")] private static extern string _RemoveAdsPrice();
    [DllImport("__Internal")] private static extern void _RemoveAdsShowAlert(string title, string message);
#endif

    // ===========================================================
    // Startup
    // ===========================================================

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void CreateInstance()
    {
        var go = new GameObject(nameof(RemoveAdsPurchase));
        go.AddComponent<RemoveAdsPurchase>();
        DontDestroyOnLoad(go);

#if UNITY_IOS && !UNITY_EDITOR
        // Checks what this Apple ID already owns and loads the price
        _RemoveAdsStart(PRODUCT_ID);
#endif
    }

    // ===========================================================
    // Public Methods
    // ===========================================================

    public static void Buy()
    {
        if (IsOwned || IsBusy) return;
        IsBusy = true;

#if UNITY_IOS && !UNITY_EDITOR
        _RemoveAdsBuy();
#else
        // No App Store in the editor, pretend the purchase went through
        Debug.Log("[RemoveAdsPurchase] Editor: simulating a successful purchase");
        IsBusy = false;
        SetOwned(true);
        OnResult?.Invoke(Result.Purchased);
#endif
    }

    // Apple requires a way for players to get a purchase back on a new or reset device
    public static void Restore()
    {
        if (IsBusy) return;
        IsBusy = true;

#if UNITY_IOS && !UNITY_EDITOR
        _RemoveAdsRestore();
#else
        Debug.Log("[RemoveAdsPurchase] Editor: simulating a restore");
        IsBusy = false;
        OnResult?.Invoke(IsOwned ? Result.Restored : Result.NothingToRestore);
#endif
    }

    // Localized price such as "$1.99", or an empty string until the App Store has answered
    public static string Price()
    {
#if UNITY_IOS && !UNITY_EDITOR
        return _RemoveAdsPrice() ?? "";
#else
        return "$0.99";
#endif
    }

    // Shows a native iOS alert with an OK button (just logs in the editor)
    public static void ShowMessage(string title, string message)
    {
#if UNITY_IOS && !UNITY_EDITOR
        _RemoveAdsShowAlert(title, message);
#else
        Debug.Log($"[RemoveAdsPurchase] Alert: {title} - {message}");
#endif
    }

#if UNITY_EDITOR
    // Lets you see ads again in the editor after a simulated purchase
    [UnityEditor.MenuItem("Tools/Remove Ads/Reset Purchase (Editor)")]
    private static void ResetEditorPurchase()
    {
        SetOwned(false);
        Debug.Log("[RemoveAdsPurchase] Editor: purchase reset, ads are back on");
    }
#endif

    // ===========================================================
    // Mono Methods
    // ===========================================================

#if UNITY_IOS && !UNITY_EDITOR
    // The App Store answers on its own threads, so check its state once a frame on the main thread
    void Update()
    {
        // Only trust "not owned" after the App Store has checked, so a slow launch never turns ads back on
        if (IsEntitlementChecked)
        {
            bool owned = _RemoveAdsIsOwned() == 1;
            if (owned != IsOwned) SetOwned(owned);
        }

        var result = (Result)_RemoveAdsResult();
        if (result != Result.None && result != Result.Busy)
        {
            _RemoveAdsClearResult();
            IsBusy = false;
            Debug.Log($"[RemoveAdsPurchase] Result: {result}");
            OnResult?.Invoke(result);
        }
    }
#endif

    // ===========================================================
    // Private Methods
    // ===========================================================

    private static void SetOwned(bool owned)
    {
        if (owned == IsOwned) return;

        Save.SaveIntProperty(SaveProperties.RemoveAdsOwned, owned ? 1 : 0);
        PlayerPrefs.Save();
        Debug.Log($"[RemoveAdsPurchase] Remove Ads owned: {owned}");
        OnOwnedChanged?.Invoke(owned);
    }
}
