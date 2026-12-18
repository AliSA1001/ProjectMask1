using UnityEngine;

public enum CardSpell { None, BloodMoon, BlackFog }

// what a spell does to the room: the blood moon turns the light red, the black fog rolls over the table and takes the
// light away. Also the fire and the sparks when a fake burns
[AddComponentMenu("Shop/Cards/Card Mood")]
public class CardMood : MonoBehaviour
{
    [Header("Parts")]
    [Tooltip("The lamp over the table. Only its colour is touched, the flicker stays")]
    [SerializeField] private Light lamp;
    [Tooltip("A red light that comes up with the blood moon. Optional")]
    [SerializeField] private Light moonLight;
    [Tooltip("Dark fog that creeps over the table with the black fog")]
    [SerializeField] private ParticleSystem fog;
    [Tooltip("Flames, sparks and smoke for a burning card, moved to the card when needed")]
    [SerializeField] private ParticleSystem[] fire;
    [Tooltip("The light of that fire")]
    [SerializeField] private Light fireLight;

    [Header("Colours")]
    [Tooltip("The lamp under the blood moon")]
    [SerializeField] private Color moonLamp = new Color(1f, 0.2f, 0.12f);
    [Tooltip("The candles under the blood moon")]
    [SerializeField] private Color moonCandles = new Color(1f, 0.28f, 0.2f);
    [Tooltip("The lamp in the black fog. Darker = less light")]
    [SerializeField] private Color fogLamp = new Color(0.4f, 0.5f, 0.58f);
    [Tooltip("The candles in the black fog")]
    [SerializeField] private Color fogCandles = new Color(0.5f, 0.6f, 0.65f);
    [Tooltip("How long the light takes to change, in seconds")]
    [SerializeField, Min(0.1f)] private float fade = 1.6f;

    public Color CandleTint => spell == CardSpell.BloodMoon ? moonCandles : spell == CardSpell.BlackFog ? fogCandles : Color.white;

    private CardSpell spell;
    private Color lampColor;
    private float moonBright, fireBright, burning;

    private void Awake()
    {
        if (lamp != null) lampColor = lamp.color;
        if (moonLight != null)
        {
            moonBright = moonLight.intensity;
            moonLight.intensity = 0f;
        }
        if (fireLight != null)
        {
            fireBright = fireLight.intensity;
            fireLight.enabled = false;
        }
    }

    public void Cast(CardSpell next)
    {
        spell = next;
        if (fog == null) return;
        if (next == CardSpell.BlackFog) fog.Play();
        else fog.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    public void Burn(Vector3 where, float seconds)
    {
        burning = seconds;
        if (fire != null)
            foreach (ParticleSystem p in fire)
            {
                if (p == null) continue;
                p.transform.position = where;
                p.Play();
            }
        if (fireLight != null) fireLight.transform.position = where + Vector3.up * 0.28f;
    }

    private void Update()
    {
        float k = 1f - Mathf.Exp(-3f / fade * Time.deltaTime);
        if (lamp != null)
        {
            Color want = spell == CardSpell.BloodMoon ? moonLamp : spell == CardSpell.BlackFog ? lampColor * fogLamp : lampColor;
            lamp.color = Color.Lerp(lamp.color, want, k);
        }
        if (moonLight != null)
        {
            moonLight.intensity = Mathf.Lerp(moonLight.intensity, spell == CardSpell.BloodMoon ? moonBright : 0f, k);
            moonLight.enabled = moonLight.intensity > 0.001f;
        }

        if (burning <= 0f) return;
        burning -= Time.deltaTime;
        if (fireLight != null)
        {
            fireLight.enabled = burning > 0f;
            fireLight.intensity = fireBright * Mathf.Clamp01(burning * 3f) * (0.7f + 0.6f * Mathf.PerlinNoise(Time.time * 11f, 3f));
        }
        if (burning <= 0f && fire != null)
            foreach (ParticleSystem p in fire)
                if (p != null) p.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }
}
