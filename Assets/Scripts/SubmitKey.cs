using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Lets Space or Enter press a button, for screens where reaching for the mouse is the only thing that
/// needs a mouse. Attach it to the button and it listens for as long as that button is on screen -
/// panels are shown with SetActive, so an inactive panel's key handler is inactive with it.
///
/// One place rather than one per screen: the level-start, game-over and level-complete screens all want
/// the same behaviour, and a key check copied four times is four chances to forget the new Input System
/// path or an overlay guard.
/// </summary>
public class SubmitKey : MonoBehaviour
{
    /// <summary>
    /// Grace period before the key goes live, in real seconds. Dying while mashing Space to dash would
    /// otherwise skip straight past the screen telling you what happened.
    /// </summary>
    private const float ArmDelay = 0.5f;

    private Button _button;
    private System.Action _onSubmit;
    private float _liveAt;

    /// <summary>Make <paramref name="button"/> answer to Space and Enter as well as to a click.</summary>
    public static SubmitKey Attach(Button button, System.Action onSubmit)
    {
        if (button == null || onSubmit == null) return null;
        var key = button.gameObject.AddComponent<SubmitKey>();
        key._button = button;
        key._onSubmit = onSubmit;
        return key;
    }

    /// <summary>
    /// True on the frame Space, Enter or numpad Enter goes down. Reads the legacy input manager and the
    /// new Input System both, the way PlayerFish.ReadInput does.
    /// </summary>
    public static bool PressedThisFrame()
    {
        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)
            || Input.GetKeyDown(KeyCode.KeypadEnter))
            return true;
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame
            || kb.numpadEnterKey.wasPressedThisFrame))
            return true;
#endif
        return false;
    }

    /// <summary>Re-armed every time the screen appears, not just the first time.</summary>
    private void OnEnable()
    {
        // Unscaled: the end-of-level screens can be up while the game underneath is frozen.
        _liveAt = Time.unscaledTime + ArmDelay;
    }

    private void Update()
    {
        if (_onSubmit == null) return;                       // already fired
        if (Time.unscaledTime < _liveAt) return;
        if (_button != null && !_button.interactable) return; // the click path has taken it
        // An overlay on top of us owns the keyboard while it is up.
        if (PauseMenu.IsOpen || PlayerColorMenu.IsOpen || LevelStartIntro.IsRunning) return;
        if (!PressedThisFrame()) return;

        // One-shot: every action behind these buttons reloads the scene, and a second press during the
        // frames before that takes effect would run it twice.
        System.Action action = _onSubmit;
        _onSubmit = null;
        action();
    }
}
