using System;

// whatever actually plays the coin toss on screen. The game logic only knows this much,
// so we can swap the animation for a different one without touching any rules
public interface ICoinPresenter
{
    // playerWins is already decided before this is called. Just show it, then call onFinished
    void Play(bool playerWins, Action onFinished);
}
