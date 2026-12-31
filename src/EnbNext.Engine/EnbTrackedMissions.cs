using System.Collections.Immutable;
using EnbNext.Presentation;

namespace EnbNext.Engine;

/// <summary>
/// Keeps one character's tracked-mission list current against the mission log: completed, failed
/// and expired missions drop out, as do missions that vanished between two non-empty logs (forfeited
/// or cleared); newly given missions are added when auto-track is on.
/// </summary>
public static class EnbTrackedMissions
{
    /// <summary>Returns true when <paramref name="tracked"/> changed. <paramref name="previousIds"/> are the ids of the
    /// last non-empty log seen.</summary>
    public static bool Update(List<int> tracked, IReadOnlyList<(int Id, bool CanClear)> missions, IReadOnlyList<int> previousIds,
        IEnumerable<(int Id, bool CanClear)> newlyGiven, bool autoTrack)
    {
        bool changed = false;
        if (autoTrack)
            foreach (var mission in newlyGiven)
                if (!mission.CanClear && !tracked.Contains(mission.Id)) { tracked.Add(mission.Id); changed = true; }
        int kept = 0;
        for (int i = 0; i < tracked.Count; i++)
        {
            int id = tracked[i];
            bool remove = Find(missions, id) is { } held ? held.CanClear : missions.Count > 0 && Contains(previousIds, id);
            if (!remove) tracked[kept++] = id;
        }
        if (kept != tracked.Count) { tracked.RemoveRange(kept, tracked.Count - kept); changed = true; }
        return changed;
    }

    private static (int Id, bool CanClear)? Find(IReadOnlyList<(int Id, bool CanClear)> missions, int id)
    {
        for (int i = 0; i < missions.Count; i++) if (missions[i].Id == id) return missions[i];
        return null;
    }
    private static bool Contains(IReadOnlyList<int> ids, int id)
    {
        for (int i = 0; i < ids.Count; i++) if (ids[i] == id) return true;
        return false;
    }
}
