using UnityEngine;
using System.Collections;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance;

    [Header("Gameplay SFX")]
    [SerializeField] private AudioClip kickClip;
    [SerializeField] private AudioClip goalNetClip;
    [SerializeField] private AudioClip goalPostClip;
    [SerializeField] private AudioClip missClip;
    [SerializeField] private AudioClip lifePickupClip;
    [SerializeField] private AudioClip comboClip;
    [SerializeField] private AudioClip groundBounceClip;

    [Header("Music")]
    [SerializeField] private AudioClip menuMusic;
    [SerializeField] private AudioClip gameplayMusic;
    [SerializeField] private float musicFadeDuration = 0.6f;

    [Header("Event SFX")]
    [SerializeField] private AudioClip highScoreClip;
    [SerializeField] private AudioClip cheerClip;
    [SerializeField] private AudioClip gameOverClip;

    [Header("Countdown")]
    [SerializeField] private AudioClip tickingClip;
    [SerializeField] private AudioClip startWhistleClip;
    [SerializeField] private AudioClip endWhistleClip;
    [SerializeField] private AudioClip countdownClip;


    [Header("UI")]
    [SerializeField] private AudioClip selectionClip;

    [Header("Settings")]
    [SerializeField] private int voiceCount = 6;
    [SerializeField] private float comboPitchStep = 0.09f;

    [Header("Critical-Time Ticking")]
    [SerializeField] private float tickInterval = 0.5f;

    private AudioSource[] voices;
    private int voiceIndex = 0;
    private AudioSource musicSource;
    private Coroutine musicFadeRoutine;
    private AudioSource cheerVoice;
    private AudioSource tickSource;
    private bool tickingActive = false;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else { Destroy(gameObject); return; }

        voices = new AudioSource[voiceCount];
        for (int i = 0; i < voiceCount; i++)
        {
            voices[i] = gameObject.AddComponent<AudioSource>();
            voices[i].playOnAwake = false;
        }

        musicSource = gameObject.AddComponent<AudioSource>();
        musicSource.playOnAwake = false;
        musicSource.loop = true;

        cheerVoice = gameObject.AddComponent<AudioSource>();
        cheerVoice.playOnAwake = false;

        tickSource = gameObject.AddComponent<AudioSource>();
        tickSource.playOnAwake = false;
        tickSource.loop = false;
    }

    public void SetCriticalTicking(bool active)
    {
        if (tickingActive == active) return;
        tickingActive = active;

        if (active)
        {
            StartCoroutine(TickLoop());
        }
        else if (tickSource != null)
        {
            tickSource.Stop();   // also cut the one currently playing
        }
    }

    private IEnumerator TickLoop()
    {
        while (tickingActive)
        {
            if (tickingClip != null && tickSource != null)
            {
                tickSource.pitch = 1f;
                tickSource.PlayOneShot(tickingClip, 0.7f * SettingsManager.GetSfxVolume());
            }

            // Manual timer instead of WaitForSeconds so the flag is still checked when timeScale = 0
            float t = 0f;
            while (t < tickInterval && tickingActive)
            {
                t += Time.deltaTime;   // stops while paused, which is intended
                yield return null;
            }
        }
    }

    public void StopAll()
    {
        tickingActive = false;
        if (tickSource != null) tickSource.Stop();

        if (voices != null)
            foreach (var v in voices)
                if (v != null) v.Stop();
    }

    private void Play(AudioClip clip, float volume, float pitch)
    {
        if (clip == null || voices == null) return;

        AudioSource s = voices[voiceIndex];
        voiceIndex = (voiceIndex + 1) % voices.Length;

        s.clip = clip;
        s.volume = volume * SettingsManager.GetSfxVolume();
        s.pitch = pitch;
        s.Play();
    }

    // --- Gameplay ---
    public void PlayKick(float power)
    {
        Play(kickClip, Mathf.Lerp(0.5f, 1f, power), Mathf.Lerp(1.15f, 0.9f, power));
    }

    public void PlayGoal(int comboMultiplier)
    {
        Play(goalNetClip, 1f, 1f + (comboMultiplier - 1) * comboPitchStep);

        if (cheerClip != null && cheerVoice != null)
        {
            cheerVoice.clip = cheerClip;
            cheerVoice.volume = 0.6f * SettingsManager.GetSfxVolume();
            cheerVoice.pitch = 1f;
            cheerVoice.Play();
        }
    }

    public void PlayPost()
    {
        Play(goalPostClip, 0.9f, Random.Range(0.95f, 1.05f));
    }

    public void PlayBounce(float impact)
    {
        // No dedicated bounce clip: reuse the post clip at lower volume
        Play(goalPostClip, Mathf.Lerp(0.15f, 0.5f, impact), Random.Range(0.9f, 1.1f));
    }

    public void PlayMiss()
    {
        // Cut the crowd cheer so it doesn't clash with the boo
        if (cheerVoice != null) cheerVoice.Stop();

        Play(missClip, 0.8f, 1f);
    }
    public void PlayLifePickup() => Play(lifePickupClip, 1f, 1f);

    public void PlayCombo(int combo)
    {
        // Pitch climbs as the combo grows
        Play(comboClip, 0.85f, 1f + (combo - 2) * 0.12f);
    }

    public void PlayGroundBounce(float impact)
    {
        Play(groundBounceClip, Mathf.Lerp(0.2f, 0.7f, impact), Random.Range(0.92f, 1.08f));
    }

    // --- Events ---
    public void PlayHighScore() => Play(highScoreClip, 1f, 1f);
    public void PlayGameOver() => Play(gameOverClip, 1f, 1f);
    public void PlayStartWhistle() => Play(startWhistleClip, 1f, 1f);
    public void PlayEndWhistle() => Play(endWhistleClip, 1f, 1f);
    public void PlayMenuMusic() => SwitchMusic(menuMusic);
    public void PlayGameplayMusic() => SwitchMusic(gameplayMusic);

    public void StopMusic()
    {
        if (musicFadeRoutine != null) StopCoroutine(musicFadeRoutine);
        musicFadeRoutine = StartCoroutine(FadeOutMusic());
    }
    
    private void SwitchMusic(AudioClip clip)
    {
        if (clip == null || musicSource == null) return;
        if (musicSource.clip == clip && musicSource.isPlaying) return;
    
        if (musicFadeRoutine != null) StopCoroutine(musicFadeRoutine);
        musicFadeRoutine = StartCoroutine(CrossfadeMusic(clip));
    }
    
    private IEnumerator CrossfadeMusic(AudioClip newClip)
    {
        float targetVol = SettingsManager.GetMusicVolume();
    
        // Fade out whatever is playing
        if (musicSource.isPlaying)
        {
            float startVol = musicSource.volume;
            float e = 0f;
            while (e < musicFadeDuration)
            {
                e += Time.unscaledDeltaTime;
                musicSource.volume = Mathf.Lerp(startVol, 0f, e / musicFadeDuration);
                yield return null;
            }
        }
    
        musicSource.clip = newClip;
        musicSource.volume = 0f;
        musicSource.Play();
    
        // Fade in the new track
        float e2 = 0f;
        while (e2 < musicFadeDuration)
        {
            e2 += Time.unscaledDeltaTime;
            musicSource.volume = Mathf.Lerp(0f, targetVol, e2 / musicFadeDuration);
            yield return null;
        }
    
        musicSource.volume = targetVol;
        musicFadeRoutine = null;
    }
    
    private IEnumerator FadeOutMusic()
    {
        float startVol = musicSource.volume;
        float e = 0f;
        while (e < musicFadeDuration)
        {
            e += Time.unscaledDeltaTime;
            musicSource.volume = Mathf.Lerp(startVol, 0f, e / musicFadeDuration);
            yield return null;
        }
        musicSource.Stop();
        musicFadeRoutine = null;
    }
    
    // Called when the SettingsManager slider changes
    public void RefreshMusicVolume()
    {
        if (musicSource != null && musicFadeRoutine == null)
            musicSource.volume = SettingsManager.GetMusicVolume();
    }

    // Played once when the countdown starts (the clip covers the whole countdown)
    public void PlayCountdown() => Play(countdownClip, 1f, 1f);

    // --- UI ---
    public void PlaySelection() => Play(selectionClip, 0.7f, 1f);
}