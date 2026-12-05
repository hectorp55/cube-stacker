using UnityEngine;
using UnityEngine.UI;

// The Remove Ads icon on the title screen. Tapping it starts the App Store purchase.
// It hides itself once the player owns Remove Ads.
[RequireComponent(typeof(Button))]
public class RemoveAdsButton : MonoBehaviour
{
    private Button button;

    // ===========================================================
    // Mono Methods
    // ===========================================================

    void Awake()
    {
        button = GetComponent<Button>();
    }

    void OnEnable()
    {
        if (RemoveAdsPurchase.IsOwned)
        {
            gameObject.SetActive(false);
            return;
        }

        RemoveAdsPurchase.OnOwnedChanged += OnOwnedChanged;
        RemoveAdsPurchase.OnResult += OnResult;
        button.interactable = !RemoveAdsPurchase.IsBusy;
    }

    void OnDisable()
    {
        RemoveAdsPurchase.OnOwnedChanged -= OnOwnedChanged;
        RemoveAdsPurchase.OnResult -= OnResult;
    }

    // ===========================================================
    // Public Methods
    // ===========================================================

    // Hooked up to the button's OnClick in MainScene
    public void Buy()
    {
        button.interactable = false;
        RemoveAdsPurchase.Buy();
    }

    // ===========================================================
    // Private Methods
    // ===========================================================

    private void OnOwnedChanged(bool owned)
    {
        if (owned) gameObject.SetActive(false);
    }

    // Cancelled, failed or waiting on approval: let them tap again
    private void OnResult(RemoveAdsPurchase.Result result)
    {
        if (button) button.interactable = !RemoveAdsPurchase.IsBusy;

        switch (result)
        {
            case RemoveAdsPurchase.Result.Failed:
                RemoveAdsPurchase.ShowMessage("Purchase Failed", "Something went wrong. Please try again later.");
                break;
            case RemoveAdsPurchase.Result.Pending:
                RemoveAdsPurchase.ShowMessage("Waiting for Approval", "Ads will turn off as soon as the purchase is approved.");
                break;
        }
    }
}
