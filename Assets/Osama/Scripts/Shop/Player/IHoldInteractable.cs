// something you keep the interact key down on instead of tapping it (sweeping a floor, wiping a window).
// PlayerInteraction calls Hold every frame while the key is down and the player keeps looking at it,
// and HoldEnd once when he lets go or looks away. HoldProgress fills the little ring under the prompt
public interface IHoldInteractable
{
    // false = nothing to hold for right now, the key works like a normal press
    bool WantsHold { get; }
    // 0..1, negative hides the ring
    float HoldProgress { get; }
    void Hold(float deltaTime);
    void HoldEnd();
}
