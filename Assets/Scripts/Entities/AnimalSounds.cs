using UnityEngine;

// Reproduce los sonidos de un animal: uno al entrar a cada estado de la FSM
// (transiciones) y otro para cada accion (comer, beber, dormir, morir).
public class AnimalSounds : MonoBehaviour
{
    [Header("Transiciones (al entrar a cada estado)")]
    [SerializeField] private AudioClip idleEnter;
    [SerializeField] private AudioClip seekFoodEnter;
    [SerializeField] private AudioClip seekWaterEnter;
    [SerializeField] private AudioClip seekRestEnter;

    [Header("Acciones")]
    [SerializeField] private AudioClip eat;
    [SerializeField] private AudioClip drink;
    [SerializeField] private AudioClip sleep;
    [SerializeField] private AudioClip die;

    [Header("Ajustes")]
    [SerializeField, Range(0f, 1f)] private float volume = 0.8f;
    [SerializeField] private float pitchVariation = 0.1f;
    [Tooltip("0 = se escucha igual en todo el mapa, 1 = sonido 3D segun la distancia a la camara")]
    [SerializeField, Range(0f, 1f)] private float spatialBlend = 0f;
    [SerializeField] private float drinkInterval = 1f;
    [SerializeField] private float sleepInterval = 2.5f;

    private AudioSource source;
    private float nextDrinkTime;
    private float nextSleepTime;

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        if (source == null)
            source = gameObject.AddComponent<AudioSource>();

        source.playOnAwake = false;
        source.spatialBlend = spatialBlend;
    }

    public void PlayIdle() => Play(idleEnter);
    public void PlaySeekFood() => Play(seekFoodEnter);
    public void PlaySeekWater() => Play(seekWaterEnter);
    public void PlaySeekRest() => Play(seekRestEnter);
    public void PlayEat() => Play(eat);

    // Beber y dormir se llaman cada frame mientras dura la accion,
    // asi que se repiten cada cierto intervalo
    public void PlayDrink()
    {
        if (Time.time < nextDrinkTime)
            return;

        nextDrinkTime = Time.time + drinkInterval;
        Play(drink);
    }

    public void PlaySleep()
    {
        if (Time.time < nextSleepTime)
            return;

        nextSleepTime = Time.time + sleepInterval;
        Play(sleep);
    }

    // El animal se destruye al morir, por eso el sonido se reproduce en un objeto aparte
    public void PlayDie()
    {
        if (die != null)
            AudioSource.PlayClipAtPoint(die, transform.position, volume);
    }

    private void Play(AudioClip clip)
    {
        if (clip == null || source == null)
            return;

        source.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
        source.PlayOneShot(clip, volume);
    }
}
