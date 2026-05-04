using UnityEngine;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance;

    [Header("Sources")]
    [SerializeField] private AudioSource musicSource;
    [SerializeField] private AudioSource fxSource;

    [Header("Musiques")]
    [SerializeField] private AudioClip backgroundMusic;

    [Header("FX - Gameplay")]
    [SerializeField] private AudioClip beeFlyAwayClip;
    [SerializeField] private AudioClip ladybugSlideClip;
    [SerializeField] private AudioClip leafDepartClip;
    [SerializeField] private AudioClip beeTouchClip;
    [SerializeField] private AudioClip victoryClip;
    [SerializeField, Range(0f, 1f)] private float beeTouchVolume = 0.6f;

    [Header("FX - UI")]
    [SerializeField] private AudioClip menuValidateClip;

    void Awake()
    {
        // Singleton : une seule instance qui persiste entre les scènes
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        PlayMusic(backgroundMusic);
    }

    public void PlayMusic(AudioClip clip)
    {
        if (clip == null) return;
        musicSource.clip = clip;
        musicSource.loop = true;
        musicSource.Play();
    }

    public void PlayFX(AudioClip clip)
    {
        if (clip == null) return;
        fxSource.PlayOneShot(clip);
    }

    private void PlayFX(AudioClip clip, float volume)
    {
        if (clip == null) return;
        fxSource.PlayOneShot(clip, Mathf.Clamp01(volume));
    }

    public void PlayBeeFlyAway()
    {
        PlayFX(beeFlyAwayClip);
    }

    public void PlayLadybugSlide()
    {
        PlayFX(ladybugSlideClip);
    }

    public void PlayLeafDepart()
    {
        PlayFX(leafDepartClip);
    }

    public void PlayBeeTouch()
    {
        PlayFX(beeTouchClip, beeTouchVolume);
    }

    public void PlayVictory()
    {
        PlayFX(victoryClip);
    }

    public void PlayMenuValidate()
    {
        PlayFX(menuValidateClip);
    }
}