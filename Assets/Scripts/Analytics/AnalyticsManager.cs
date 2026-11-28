using System;
using Firebase;
using Firebase.Analytics;
using UnityEngine;
using UnityEngine.SceneManagement;

public class AnalyticsManager : Singleton
{
    private const string ROUND_PLAYED_EVENT = "round_played";
    private const string AD_SHOWN_EVENT = "ad_shown";
    private const string TRIPLE_PLACES_PARAMETER = "triple_places";
    private const string SINGLE_PLACES_PARAMETER = "single_places";

    // Events are skipped until Firebase has finished starting up
    private static bool isReady = false;
    // Last screen shown, so the first one can still be logged once Firebase is ready
    private static string currentScreen;

    // ===========================================================
    // Mono Methods
    // ===========================================================

    void Start()
    {
        if (IsDuplicate) return;

        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += OnSceneLoaded;
        // The scene this manager lives in has already loaded, so record it now
        RecordScreen(GetScreenName(SceneManager.GetActiveScene().name));
        InitializeFirebase();
    }

    void OnDestroy()
    {
        if (IsDuplicate) return;

        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    // ===========================================================
    // Public Methods
    // ===========================================================

    // Call this when a round ends
    public static void RecordRoundPlayed(int score, int triplePlaces, int singlePlaces)
    {
        if (!isReady) return;

        FirebaseAnalytics.LogEvent(
            ROUND_PLAYED_EVENT,
            new Parameter(FirebaseAnalytics.ParameterScore, score),
            new Parameter(TRIPLE_PLACES_PARAMETER, triplePlaces),
            new Parameter(SINGLE_PLACES_PARAMETER, singlePlaces));
    }

    // Call this when the player moves to a new screen, for example when a round starts
    public static void RecordScreen(string screenName)
    {
        if (string.IsNullOrEmpty(screenName) || screenName == currentScreen) return;

        currentScreen = screenName;
        LogScreenView(screenName);
    }

    // Call this when an ad appears on screen
    public static void RecordAdShown()
    {
        if (!isReady) return;

        FirebaseAnalytics.LogEvent(AD_SHOWN_EVENT);
    }

    // ===========================================================
    // Private Methods
    // ===========================================================

    private static void LogScreenView(string screenName)
    {
        if (!isReady || string.IsNullOrEmpty(screenName)) return;

        // Screen class is set too, otherwise iOS fills it with the view controller name
        FirebaseAnalytics.LogEvent(
            FirebaseAnalytics.EventScreenView,
            new Parameter(FirebaseAnalytics.ParameterScreenName, screenName),
            new Parameter(FirebaseAnalytics.ParameterScreenClass, screenName));
    }

    private static string GetScreenName(string sceneName)
    {
        switch (sceneName)
        {
            case Scenes.MAIN_SCENE: return Screens.MAIN_MENU;
            case Scenes.SCORE_SCENE: return Screens.GAME_OVER;
            case Scenes.STATS_SCENE: return Screens.STATS;
            case Scenes.SETTINGS_SCENE: return Screens.SETTINGS;
            default: return sceneName;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        RecordScreen(GetScreenName(scene.name));
    }

    // Users, sessions and engagement time are tracked automatically once this is done
    private async void InitializeFirebase()
    {
        try
        {
            DependencyStatus status = await FirebaseApp.CheckAndFixDependenciesAsync();

            if (status != DependencyStatus.Available)
            {
                Debug.LogError($"Firebase could not start: {status}");
                return;
            }

            FirebaseAnalytics.SetAnalyticsCollectionEnabled(true);
            isReady = true;
            // Log the screen the player was already on while Firebase started
            LogScreenView(currentScreen);
            Debug.Log("Firebase Analytics ready");
        }
        catch (Exception e)
        {
            // Analytics should never get in the way of the game
            Debug.LogException(e);
        }
    }
}
