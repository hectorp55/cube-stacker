using UnityEngine;

public class BackgroundMusic : MonoBehaviour
{
    private static BackgroundMusic instance;

    [Tooltip("Seconds to fade the music in each time the song starts or loops.")]
    public float fadeInSeconds = 4f;

    [Tooltip("Seconds cut off the end of the song before it loops (skips the long quiet outro).")]
    public float trimEndSeconds = 12f;

    [Tooltip("Seconds to fade out just before the trimmed end, so the cut isn't abrupt.")]
    public float fadeOutSeconds = 2f;

    [Tooltip("Seconds of silence between the end of the song and the next loop.")]
    public float pauseBetweenLoops = 0.5f;

    private const string MusicSourceName = "Music Source";

    private AudioSource musicSource;
    private float targetVolume = 1f;
    private float fadeTimer;
    private float pauseTimer;
    private bool waitingToRestart;

    // ===========================================================
    // Mono Methods
    // ===========================================================

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            // Another instance exists, destroy this one
            Destroy(gameObject);
            return;
        }

        // This is the first instance
        instance = this;
        DontDestroyOnLoad(gameObject);

        Transform child = transform.Find(MusicSourceName);
        if (child)
        {
            musicSource = child.GetComponent<AudioSource>();
        }

        if (musicSource)
        {
            targetVolume = musicSource.volume;
            // Loop manually so each pass can fade in
            musicSource.loop = false;
            musicSource.playOnAwake = false;
        }
        else
        {
            Debug.LogWarning("BackgroundMusic: no '" + MusicSourceName + "' child AudioSource found");
        }
    }

    private void Start()
    {
        if (musicSource && !musicSource.isPlaying)
        {
            StartSong();
        }
    }

    private void Update()
    {
        if (!musicSource) return;

        if (musicSource.isPlaying)
        {
            float volume = targetVolume;

            if (fadeTimer < fadeInSeconds)
            {
                fadeTimer += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(fadeTimer / fadeInSeconds);
                // Ease-in curve so the start feels softer
                volume *= t * t;
            }

            AudioClip clip = musicSource.clip ? musicSource.clip : musicSource.resource as AudioClip;
            if (clip && trimEndSeconds > 0f)
            {
                float endTime = clip.length - trimEndSeconds;
                float remaining = endTime - musicSource.time;
                if (remaining <= 0f)
                {
                    musicSource.Stop();
                    return;
                }
                if (fadeOutSeconds > 0f && remaining < fadeOutSeconds)
                {
                    volume *= remaining / fadeOutSeconds;
                }
            }

            musicSource.volume = volume;
            return;
        }

        // Song finished (or app was paused) - wait, then start the next loop
        if (!waitingToRestart)
        {
            waitingToRestart = true;
            pauseTimer = 0f;
        }

        pauseTimer += Time.unscaledDeltaTime;
        if (pauseTimer >= pauseBetweenLoops)
        {
            StartSong();
        }
    }

    // ===========================================================
    // Private Methods
    // ===========================================================

    private void StartSong()
    {
        waitingToRestart = false;
        fadeTimer = 0f;
        musicSource.volume = fadeInSeconds > 0f ? 0f : targetVolume;
        musicSource.Play();
    }
}
