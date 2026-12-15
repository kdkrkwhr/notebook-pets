using System;

namespace NoteBuddy.UnityGame
{
    // Snapshots are read-only in the player. KST, rewards and growth come from the service.
    [Serializable]
    public sealed class AtelierLifeState
    {
        public string day, host, task;
        public int minute, revision, coins;
        public bool taskDone, visited, claimed, paid;
        public LifeGarden garden;
        public ResidentProgress[] residents;
        public string[] seals;
        public LifeProgress[] progress;
        public DiaryPage[] pages;

        internal int Steps(string theme)
        {
            if (progress != null)
                foreach (var step in progress)
                    if (step.id == theme) return step.count;
            return 0;
        }

        internal bool HasSeal(string theme) => seals != null && Array.IndexOf(seals, theme) >= 0;
        internal bool HasSnapshot => pages != null && pages.Length != 0 && pages[0].day == day && pages[0].hasPhoto;
    }

    [Serializable]
    public sealed class LifeGarden
    {
        public string stage, crop;
        public int count, waitSeconds;
    }

    [Serializable]
    public sealed class LifeProgress
    {
        public string id;
        public int count;
    }

    [Serializable]
    public sealed class DiaryPage
    {
        public string day, line;
        public bool hasPhoto;
        public int count;
    }

    [Serializable]
    public sealed class PlayerUpdate
    {
        public string status, version, notes, sha256, filename;
        public int size;
    }
}
