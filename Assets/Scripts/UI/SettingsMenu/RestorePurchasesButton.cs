using UnityEngine;
using UnityEngine.UI;

// The "Restore Purchases" button on the Settings screen. Apple requires a way to get
// a purchase back on a new or reset device. Shows a short iOS alert with the outcome.
[RequireComponent(typeof(Button))]
public class RestorePurchasesButton : MonoBehaviour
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
        RemoveAdsPurchase.OnResult += OnResult;
        button.interactable = !RemoveAdsPurchase.IsBusy;
    }

    void OnDisable()
    {
        RemoveAdsPurchase.OnResult -= OnResult;
    }

    // ===========================================================
    // Public Methods
    // ===========================================================

    // Hooked up to the button's OnClick in SettingsScene
    public void Restore()
    {
        button.interactable = false;
        RemoveAdsPurchase.Restore();
    }

    // ===========================================================
    // Private Methods
    // ===========================================================

    private void OnResult(RemoveAdsPurchase.Result result)
    {
        if (button) button.interactable = !RemoveAdsPurchase.IsBusy;

        switch (result)
        {
            case RemoveAdsPurchase.Result.Restored:
                RemoveAdsPurchase.ShowMessage("Purchases Restored", "Ads are turned off. Thanks for your support!");
                break;
            case RemoveAdsPurchase.Result.NothingToRestore:
                RemoveAdsPurchase.ShowMessage("Nothing to Restore", "No previous purchases were found for this Apple ID.");
                break;
        }
    }
}
