using UnityEngine;

// one look for one area: the screen overlay plus how far the post fx get pushed while the player is inside.
// make one per area (grass, steam, smoke, bush) from Assets > Create > Shop > Ambience Profile
[CreateAssetMenu(menuName = "Shop/Ambience Profile", fileName = "AmbienceProfile")]
public class AmbienceProfileSO : ScriptableObject
{
    [Tooltip("Just a label, nothing reads it")]
    public string displayName = "Area";

    [Header("Screen overlay")]
    [Tooltip("PNG from Assets/Osama/Art/Ambience. Leave it empty for an area that only changes the post fx")]
    public Sprite overlay;
    [Tooltip("Tints the overlay, the alpha here multiplies with Overlay Alpha")]
    public Color overlayTint = Color.white;
    [Range(0f, 1f)] public float overlayAlpha = 0.85f;
    [Tooltip("Seconds to fade in when he walks in")]
    public float fadeIn = 0.8f;
    [Tooltip("Seconds to fade out when he walks out")]
    public float fadeOut = 1.2f;

    [Header("Overlay motion")]
    [Tooltip("How far it sways sideways, in canvas pixels")]
    public float swayX = 14f;
    [Tooltip("How far it sways up and down, in canvas pixels")]
    public float swayY = 7f;
    [Tooltip("Sways per second. Low and slow reads better than fast")]
    public float swaySpeed = 0.18f;
    [Tooltip("Extra alpha breathing on top of the fade. 0 = steady, good for grass. 0.3 = steam")]
    [Range(0f, 0.6f)] public float pulse = 0f;
    [Tooltip("Slow zoom in and out. 0 = off")]
    [Range(0f, 0.25f)] public float breathScale = 0f;

    [Header("Post fx")]
    [Tooltip("Unticked = this area leaves the picture alone and only draws the overlay")]
    public bool usePostFx = true;
    [Range(0f, 1f)] public float vignette = 0.3f;
    public Color vignetteColor = Color.black;
    [Range(0.01f, 1f)] public float vignetteSmoothness = 0.4f;
    [Tooltip("Minus drains the colour, plus makes it louder")]
    [Range(-100f, 100f)] public float saturation = 0f;
    [Range(-100f, 100f)] public float contrast = 0f;
    [Tooltip("Stops in light. Minus darkens the whole picture")]
    [Range(-2f, 2f)] public float exposure = 0f;
    [Tooltip("Multiplies the picture, so a green filter greens the whole area. White = off")]
    public Color colorFilter = Color.white;
}
