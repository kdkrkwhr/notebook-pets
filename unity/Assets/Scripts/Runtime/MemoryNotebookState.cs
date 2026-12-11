using System;

namespace NoteBuddy.UnityGame
{
    [Serializable]
    public sealed class MemoryNotebookState
    {
        public MemoryMilestone[] milestones;
        public MemoryQuote[] quotes, recent;
    }

    [Serializable]
    public sealed class MemoryMilestone
    {
        public string kind, region;
        public int stage;
        public double at;
        public bool hasDate;
    }

    [Serializable]
    public sealed class MemoryQuote
    {
        public string turnId, speaker, text;
    }
}
