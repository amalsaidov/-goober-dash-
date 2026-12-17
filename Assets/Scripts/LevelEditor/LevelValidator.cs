using System.Collections.Generic;

/// <summary>Severity of a validation finding. Errors block Test/Save/Share;
/// warnings are surfaced (toast) but never block.</summary>
public enum IssueSeverity { Error, Warning }

/// <summary>One validation finding with a human-readable message.</summary>
public struct ValidationIssue
{
    public IssueSeverity severity;
    public string message;
    public ValidationIssue(IssueSeverity s, string m) { severity = s; message = m; }
}

/// <summary>
/// Completability / budget checks for a <see cref="LevelData"/>, surfaced in the
/// editor before Test / Save / Share. Promotes the old
/// <see cref="LevelData.IsPlayable"/> ("non-empty + has a finish") into a richer,
/// tiered check while keeping that exact pair as the only HARD gate.
///
/// Policy (per editor spec): a level is blocked from Test/Save/Share ONLY when it
/// is empty or has no finish ("truly broken"). Everything else — over the object
/// cap, finish not beyond start / possibly unreachable, suspicious bounds — is a
/// non-blocking WARNING. Placement itself is capped separately in the controller.
/// </summary>
public static class LevelValidator
{
    /// <summary>Maximum gameplay objects per level (share-code + rebuild budget).</summary>
    public const int OBJECT_CAP = 300;

    /// <summary>Sanity bound: coordinates outside this are almost certainly a mistake.</summary>
    const float COORD_LIMIT = 10000f;

    /// <summary>HARD gate. True iff the level may be tested/saved/shared.
    /// Mirrors the original <see cref="LevelData.IsPlayable"/> semantics exactly,
    /// so existing saved levels / share codes behave identically.</summary>
    public static bool CanPublish(LevelData level, out string reason)
    {
        reason = "";
        if (level == null || level.blocks == null || level.blocks.Count == 0)
        {
            reason = "Level is empty";
            return false;
        }
        bool hasFinish = false;
        foreach (var b in level.blocks)
            if (b.Type == BlockType.Finish) { hasFinish = true; break; }
        if (!hasFinish) { reason = "No finish line placed"; return false; }
        return true;
    }

    /// <summary>Full tiered report (errors + warnings), e.g. for diagnostics.</summary>
    public static List<ValidationIssue> Validate(LevelData level)
    {
        var issues = new List<ValidationIssue>();
        if (level == null)
        {
            issues.Add(new ValidationIssue(IssueSeverity.Error, "No level"));
            return issues;
        }

        int count = level.blocks != null ? level.blocks.Count : 0;

        if (count == 0)
            issues.Add(new ValidationIssue(IssueSeverity.Error, "Level is empty"));

        BlockData finish = null;
        if (level.blocks != null)
        {
            foreach (var b in level.blocks)
                if (b.Type == BlockType.Finish) { finish = b; break; }
        }
        if (finish == null)
            issues.Add(new ValidationIssue(IssueSeverity.Error, "No finish line placed"));

        // Over cap is a WARNING (placement is hard-capped elsewhere; an imported
        // level may still exceed it, and per policy that must not block sharing).
        if (count > OBJECT_CAP)
            issues.Add(new ValidationIssue(IssueSeverity.Warning,
                $"Over the object cap ({count}/{OBJECT_CAP}) - may be slow to share"));

        // Race flows left->right: a finish at/behind the start is likely unreachable.
        if (finish != null && finish.x <= level.startX)
            issues.Add(new ValidationIssue(IssueSeverity.Warning,
                "Finish is not beyond the start - finish may be unreachable"));

        // Bounds sanity (no explicit author bounds yet): flag wild coordinates.
        if (level.blocks != null)
        {
            foreach (var b in level.blocks)
            {
                if (Mathf_Abs(b.x) > COORD_LIMIT || Mathf_Abs(b.y) > COORD_LIMIT)
                {
                    issues.Add(new ValidationIssue(IssueSeverity.Warning,
                        "A block is far outside normal bounds"));
                    break;
                }
            }
        }

        return issues;
    }

    /// <summary>Just the warning messages (soft issues) for a quick toast.</summary>
    public static List<string> Warnings(LevelData level)
    {
        var list = new List<string>();
        foreach (var i in Validate(level))
            if (i.severity == IssueSeverity.Warning) list.Add(i.message);
        return list;
    }

    // Local abs to avoid pulling UnityEngine into a pure-data validator.
    static float Mathf_Abs(float v) => v < 0f ? -v : v;
}
