namespace ScreenChick.Input;

/// <summary>
/// Decides what happens to each press and release of the right mouse button. A press that was kept from the
/// window takes its release with it, so no window ever sees half a click.
/// </summary>
public sealed class RightClickRouter(Func<int, int, PasteDecision> decidePaste)
{
    private bool _held;

    public KeyResult Process(bool isDown, int x, int y, bool isOwnInjected)
    {
        if (isOwnInjected) return default;

        if (!isDown)
        {
            var swallow = _held;
            _held = false;
            return new KeyResult(swallow, KeyAction.None);
        }

        var decision = decidePaste(x, y);
        _held = decision != PasteDecision.Pass;
        return new KeyResult(_held, decision == PasteDecision.Trigger ? KeyAction.RightClickPaste : KeyAction.None);
    }
}
