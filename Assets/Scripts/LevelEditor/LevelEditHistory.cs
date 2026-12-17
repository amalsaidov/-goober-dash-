using System.Collections.Generic;

/// <summary>
/// Snapshot-based undo/redo for the level editor. Because the stretchable-
/// rectangle model keeps a level to tens of blocks (not thousands of tiles),
/// whole-<see cref="LevelData"/> snapshots via <see cref="LevelData.Clone"/> are
/// cheap and bullet-proof — no per-command inverse logic to get wrong.
///
/// Usage: call <see cref="Record"/> (or push a pre-made snapshot via
/// <see cref="PushSnapshot"/>) BEFORE mutating the live level. <see cref="Undo"/>
/// and <see cref="Redo"/> take the current level and return the state to become
/// current (already a fresh deep copy, no shared references), or null when the
/// corresponding stack is empty.
/// </summary>
public class LevelEditHistory
{
    public const int CAP = 100;

    readonly List<LevelData> undo = new List<LevelData>();
    readonly List<LevelData> redo = new List<LevelData>();

    public bool CanUndo => undo.Count > 0;
    public bool CanRedo => redo.Count > 0;

    /// <summary>Push an already-cloned snapshot of the pre-mutation state.
    /// Ownership transfers to the history (caller must not keep mutating it).</summary>
    public void PushSnapshot(LevelData snapshot)
    {
        if (snapshot == null) return;
        undo.Add(snapshot);
        if (undo.Count > CAP) undo.RemoveAt(0);
        redo.Clear();
    }

    /// <summary>Snapshot the current level before a mutation.</summary>
    public void Record(LevelData current)
    {
        if (current == null) return;
        PushSnapshot(current.Clone());
    }

    /// <summary>Returns the previous state to restore, or null if none.</summary>
    public LevelData Undo(LevelData current)
    {
        if (undo.Count == 0) return null;
        if (current != null)
        {
            redo.Add(current.Clone());
            if (redo.Count > CAP) redo.RemoveAt(0);
        }
        var state = undo[undo.Count - 1];
        undo.RemoveAt(undo.Count - 1);
        return state;
    }

    /// <summary>Returns the next (redo) state to restore, or null if none.</summary>
    public LevelData Redo(LevelData current)
    {
        if (redo.Count == 0) return null;
        if (current != null)
        {
            undo.Add(current.Clone());
            if (undo.Count > CAP) undo.RemoveAt(0);
        }
        var state = redo[redo.Count - 1];
        redo.RemoveAt(redo.Count - 1);
        return state;
    }

    /// <summary>Drop all history (used on New / Load / Import — a fresh document).</summary>
    public void Clear()
    {
        undo.Clear();
        redo.Clear();
    }
}
