using System.Collections;
using Unity.Services.LevelPlay;
using UnityEngine;

public class AdsManager : Singleton
{
    public GameObject uiElement;

    private const string IOS_APP_ID = "2371a163d";
    private const string GAMEOVER_AD_ID = "d7zkx631ve8ukqiv";
    // Show an ad on every Nth game over
    private const int ROUNDS_PER_AD = 4;
    // Seconds to wait before trying to load again after a failure
    private const float RELOAD_DELAY = 30f;
    private LevelPlayInterstitialAd interstitialAd;
    private int roundsSinceLastAd = 0;

    // ===========================================================
    // Mono Methods
    // ===========================================================

    IEnumerator Start()
    {
        if (IsDuplicate) yield break;

        DontDestroyOnLoad(gameObject);

        RemoveAdsPurchase.OnOwnedChanged += OnRemoveAdsOwnedChanged;

        // After a reinstall the saved purchase is gone, so give the App Store a moment to say
        // whether this Apple ID already bought Remove Ads before starting any ads
        float waited = 0f;
        while (!RemoveAdsPurchase.IsEntitlementChecked && waited < RemoveAdsPurchase.MAX_ENTITLEMENT_WAIT_SECONDS)
        {
            waited += Time.unscaledDeltaTime;
            yield return null;
        }

        // Paid for no ads: skip the tracking prompt and never start the ads SDK
        if (RemoveAdsPurchase.IsOwned)
        {
            Debug.Log("[AdsManager] Remove Ads owned, ads are off");
            yield break;
        }

        // Ask for tracking permission before the ads SDK starts, so it can use the answer
        yield return TrackingAuthorization.Request();

        // Test Suite only in the editor and Development Builds, never in release builds
        if (Debug.isDebugBuild)
        {
            LevelPlay.SetMetaData("is_test_suite", "enable");
            // Copy this from the Xcode console to register the phone as a LevelPlay test device
            Debug.Log($"[LevelPlaySample] Advertising ID: {TrackingAuthorization.AdvertisingId()}");
        }

        LevelPlay.OnInitSuccess += SdkInitializationCompletedEvent;
        LevelPlay.OnInitFailed += SdkInitializationFailedEvent;

        // SDK init
        LevelPlay.Init(IOS_APP_ID);
    }

    void OnDestroy()
    {
        if (IsDuplicate) return;

        LevelPlay.OnInitSuccess -= SdkInitializationCompletedEvent;
        LevelPlay.OnInitFailed -= SdkInitializationFailedEvent;
        RemoveAdsPurchase.OnOwnedChanged -= OnRemoveAdsOwnedChanged;
        interstitialAd?.DestroyAd();
    }

    // Called on every game over. Shows the preloaded ad once enough rounds have passed.
    public void LaunchInterstitialAd()
    {
        if (RemoveAdsPurchase.IsOwned) return;

        roundsSinceLastAd += 1;

        if (roundsSinceLastAd >= ROUNDS_PER_AD)
        {
            // If the ad isn't ready yet, the counter stays put and we try again next game over
            ShowInterstitialAd();
        }
    }

    public void LaunchTestSuite()
    {
        LevelPlay.LaunchTestSuite();
    }

    // ===========================================================
    // Private Methods
    // ===========================================================

    private void EnableAds()
    {
        // They may have bought Remove Ads while the SDK was starting up
        if (RemoveAdsPurchase.IsOwned) return;

        CreateInterstitialAd();
        // Preload so the ad is ready the moment it's needed
        LoadInterstitialAd();
    }

    private void CreateInterstitialAd() {
        //Create InterstitialAd instance
        interstitialAd = new LevelPlayInterstitialAd(GAMEOVER_AD_ID);

        //Subscribe InterstitialAd events
        interstitialAd.OnAdLoaded += InterstitialOnAdLoadedEvent;
        interstitialAd.OnAdLoadFailed += InterstitialOnAdLoadFailedEvent;
        interstitialAd.OnAdDisplayed += InterstitialOnAdDisplayedEvent;
        interstitialAd.OnAdDisplayFailed += InterstitialOnAdDisplayFailedEvent;
        interstitialAd.OnAdClicked += InterstitialOnAdClickedEvent;
        interstitialAd.OnAdClosed += InterstitialOnAdClosedEvent;
        interstitialAd.OnAdInfoChanged += InterstitialOnAdInfoChangedEvent;
    }

    private void LoadInterstitialAd() {
        if (RemoveAdsPurchase.IsOwned) return;
        interstitialAd?.LoadAd();
    }

    private void ShowInterstitialAd() {
        //Show InterstitialAd, check if the ad is ready before showing
        if (!RemoveAdsPurchase.IsOwned && interstitialAd != null && interstitialAd.IsAdReady())
        {
            interstitialAd.ShowAd();
            roundsSinceLastAd = 0;
        }
    }

    // Stops ads straight away when Remove Ads is bought or restored mid-session.
    // A refund only brings ads back on the next launch.
    private void DisableAds()
    {
        CancelInvoke(nameof(LoadInterstitialAd));
        interstitialAd?.DestroyAd();
        interstitialAd = null;
    }

    // ===========================================================
    // Event Handlers
    // ===========================================================

    void OnRemoveAdsOwnedChanged(bool owned)
    {
        if (owned) DisableAds();
    }

    void SdkInitializationCompletedEvent(LevelPlayConfiguration config)
    {
        Debug.Log($"[LevelPlaySample] Received SdkInitializationCompletedEvent with Config: {config}");
        EnableAds();
        // uiElement.SetActive(true);
    }

    void SdkInitializationFailedEvent(LevelPlayInitError error)
    {
        Debug.Log($"[LevelPlaySample] Received SdkInitializationFailedEvent with Error: {error}");
    }

    void InterstitialOnAdLoadedEvent(LevelPlayAdInfo adInfo)
    {
        Debug.Log($"[LevelPlaySample] Received InterstitialOnAdLoadedEvent With AdInfo: {adInfo}");
    }

    void InterstitialOnAdLoadFailedEvent(LevelPlayAdError error)
    {
        Debug.Log($"[LevelPlaySample] Received InterstitialOnAdLoadFailedEvent With Error: {error}");
        Invoke(nameof(LoadInterstitialAd), RELOAD_DELAY);
    }

    void InterstitialOnAdDisplayedEvent(LevelPlayAdInfo adInfo)
    {
        Debug.Log($"[LevelPlaySample] Received InterstitialOnAdDisplayedEvent With AdInfo: {adInfo}");
        AnalyticsManager.RecordAdShown();
    }
    void InterstitialOnAdDisplayFailedEvent(LevelPlayAdInfo adInfo, LevelPlayAdError error)
    {
        Debug.Log($"[LevelPlaySample] Received InterstitialOnAdDisplayFailedEvent With AdInfo: {adInfo} and Error: {error}");
        // This ad can't be shown, so fetch a fresh one
        LoadInterstitialAd();
    }
    void InterstitialOnAdClickedEvent(LevelPlayAdInfo adInfo)
    {
        Debug.Log($"[LevelPlaySample] Received InterstitialOnAdClickedEvent With AdInfo: {adInfo}");
    }

    void InterstitialOnAdClosedEvent(LevelPlayAdInfo adInfo)
    {
        Debug.Log($"[LevelPlaySample] Received InterstitialOnAdClosedEvent With AdInfo: {adInfo}");
        // Preload the next ad
        LoadInterstitialAd();
    }

    void InterstitialOnAdInfoChangedEvent(LevelPlayAdInfo adInfo)
    {
        Debug.Log($"[LevelPlaySample] Received InterstitialOnAdInfoChangedEvent With AdInfo: {adInfo}");
    }
}
