using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Anything the player can gaze at and confirm on (ingredients, cutting station,
/// pour bottles, stir pot, cook timer). GazeLocomotion's cone-search targets these
/// generically instead of being hard-wired to IngredientInteractable.
/// </summary>
public interface IGazeInteractable
{
    /// <summary>Transform used for the gaze cone-search distance/angle test.</summary>
    Transform GazeTransform { get; }

    /// <summary>Readable name shown in the floating hover label (e.g. "Soy Sauce", "Knife", "Pot").</summary>
    string GazeDisplayName { get; }

    /// <summary>
    /// True when this target should be highlighted + get a hover name label — i.e. it is
    /// something nameable the player is looking at, REGARDLESS of the current recipe step.
    /// GazeLocomotion's cone-search iterates these so every ingredient/tool/prop shows a label.
    /// </summary>
    bool IsGazeVisible { get; }

    /// <summary>
    /// True when this target can actually be PICKED UP right now — the strict, step-aware
    /// filter (e.g. only the currently-required ingredient, or the knife only during a Cut
    /// step). GrabSystem grabs against this so the grab restriction stays per step even
    /// though labels show for everything.
    /// </summary>
    bool IsGazeGrabbable { get; }

    void OnGazeEnter();
    void OnGazeExit();

    /// <summary>Confirm button pressed while this target is gazed.</summary>
    void OnGazeConfirm();
}

/// <summary>
/// Lightweight registry so the gaze cone-search can iterate only the live
/// interactables instead of scanning every object each frame. Interactables
/// register in OnEnable and unregister in OnDisable.
/// </summary>
public static class GazeRegistry
{
    public static readonly List<IGazeInteractable> Active = new List<IGazeInteractable>();

    public static void Register(IGazeInteractable t)
    {
        if (t != null && !Active.Contains(t)) Active.Add(t);
    }

    public static void Unregister(IGazeInteractable t)
    {
        Active.Remove(t);
    }
}
