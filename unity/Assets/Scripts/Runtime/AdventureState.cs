using System;

namespace NoteBuddy.UnityGame
{
    [Serializable]
    public sealed class AdventureState
    {
        public int stage, coins;
        public string element, choiceId;
        public bool ready, blocked;
        public GrowthRequirement[] requirements;
        public GrowthOption[] options;
        public GrowthEntry[] album;
        public WalkEvent walk;
        public DungeonEntry[] dungeons;
        public ExpeditionState expedition;
        public DungeonRun lastRun;
    }

    [Serializable]
    public sealed class GrowthRequirement
    {
        public string key;
        public int current, target;
        public bool complete;
    }

    [Serializable]
    public sealed class GrowthOption
    {
        public string id, element, title, description;
    }

    [Serializable]
    public sealed class GrowthEntry
    {
        public int stage;
        public bool reached;
        public string element, label, title, description;
        public double achievedAt;
    }

    [Serializable]
    public sealed class WalkEvent
    {
        public string kind, choiceId, title, description;
    }

    [Serializable]
    public sealed class DungeonEntry
    {
        public string id, bossElement;
        public bool discovered, cleared;
        public int roomCount;
        public double expiresAt;
    }

    [Serializable]
    public sealed class ExpeditionState
    {
        public string id, dungeonId, choiceId, phase, eventName, bossElement;
        public int roomIndex, roomCount;
        public float hp, maxHp;
    }

    [Serializable]
    public sealed class DungeonRun
    {
        public string id, dungeonId, outcome, roomKind, enemy, choice, itemId, itemName, itemRarity, bossElement;
        public int roomIndex, roomCount, coins;
        public bool complete;
        public float trapDamage, startHp, maxHp, maxEnemyHp, hp, enemyHp;
        public DungeonTurn[] turns;
    }

    [Serializable]
    public sealed class DungeonTurn
    {
        public int round;
        public float hp, enemyHp, damage, enemyDamage;
        public bool dodged, enemyDodged;
    }
}
