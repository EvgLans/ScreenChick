namespace ScreenChick.Paste;

public enum PasteGesture { CtrlV, RightClick }

/// <summary>What has happened to the clipboard since the last shot or paste.</summary>
public enum CopiedSince { Nothing, InTerminal, Elsewhere }

/// <summary>Whether a paste gesture means the shots in the strip or the clipboard as usual.</summary>
public static class PastePolicy
{
    /// <summary>
    /// Something copied later normally wins: the user wants to paste that. Copying in a terminal is weaker, because
    /// it happens by itself there: Claude Code, for one, copies whatever gets selected with the mouse. So in a terminal
    /// Ctrl+V still means the shots. A right click, the terminal's own way to paste what was selected,
    /// means them only until they have been pasted once.
    /// </summary>
    public static bool ShotsWin(PasteGesture gesture, TerminalKind target, CopiedSince copied, bool alreadyPasted)
    {
        // Elsewhere a right click opens a menu. Windows Terminal doesn't tell whether it would copy or paste.
        if (gesture == PasteGesture.RightClick && target != TerminalKind.Console) return false;

        return copied switch
        {
            CopiedSince.Nothing => true,
            CopiedSince.InTerminal => target != TerminalKind.None && (gesture == PasteGesture.CtrlV || !alreadyPasted),
            _ => false,
        };
    }
}
