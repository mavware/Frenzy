using UnityEngine;

/// <summary>
/// Marks a canvas that belongs to a DontDestroyOnLoad overlay - the pause menu and the colour picker each
/// own one, so they can draw over whatever the level has on screen.
///
/// Everything that builds level UI looks for an existing canvas first, and those searches must not hand
/// back one of these: UI parented to a surviving canvas would survive the scene reload with it, so a
/// second HUD would stack on top of the first every time a level changed.
/// </summary>
public class PersistentOverlayCanvas : MonoBehaviour
{
}
