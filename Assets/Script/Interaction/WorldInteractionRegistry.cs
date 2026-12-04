using System.Collections.Generic;
using UnityEngine;

// These types hold interaction logic, not UI layout.
public interface IWorldInteraction
{
    bool CanInteract();
    string GetInteractionText();
    void Interact();
    int InteractionPriority { get; }
    Vector3 InteractionPosition { get; }
}

public static class WorldInteractionRegistry
{
    private static readonly HashSet<MonoBehaviour> entries =
        new HashSet<MonoBehaviour>();

    public static IEnumerable<MonoBehaviour> Entries => entries;

    public static void Register(MonoBehaviour owner)
    {
        if (owner != null && owner is IWorldInteraction)
            entries.Add(owner);
    }

    public static void Unregister(MonoBehaviour owner)
    {
        entries.Remove(owner);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        entries.Clear();
    }
}

