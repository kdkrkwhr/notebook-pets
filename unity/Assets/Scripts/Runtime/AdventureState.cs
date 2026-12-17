using System;

namespace NoteBuddy.UnityGame
{
    [Serializable]
    public sealed class AdventureState
    {
        public ResidentProgress[] residents;
        public AptitudeProgress[] aptitudes;
        public int stage, coins;
        public string element, choiceId;
        public bool ready, blocked;
        public GrowthRequirement[] requirements;
        public GrowthOption[] options;
        public GrowthEntry[] album;
        public WalkEvent walk;
        public WildOutcome lastWild;
        public DungeonEntry[] dungeons;
        public ExpeditionState expedition;
        public DungeonRun lastRun;
        public WardrobeState wardrobe;
        public WalkEnergy energy;
        public StoryOutcome lastStory;
        public PersonalityScores personality;
        public DailyRoutine daily;
    }

    [Serializable] public sealed class ResidentProgress { public string id, blueprint; public int points, target; }
    [Serializable] public sealed class AptitudeProgress { public string id, path; public int points, target; }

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
        public string arc, firstLabel, secondLabel, influence, setting;
        public string species, element;
        public int level;
        public float attackMultiplier, enemyMultiplier;
        public int chapter;
    }

    [Serializable]
    public sealed class WildOutcome
    {
        public string choiceId, outcome;
        public int xp, food, rareFood;
        public float maxHp, maxEnemyHp;
        public DungeonTurn[] turns;
    }

    [Serializable]
    public sealed class WardrobeState
    {
        public CatalogItem[] items;
        public string[] equippedIds;
        public bool hasHand;
    }

    [Serializable]
    public sealed class CatalogItem
    {
        public string id, name, description, region, slot, rarity, source, fitReason;
        public int price;
        public bool owned, equipped, compatible;
    }

    [Serializable]
    public sealed class WalkEnergy
    {
        public int charges, capacity, nextInSeconds, rechargeSeconds;
    }

    [Serializable]
    public sealed class PersonalityScores
    {
        public int curiosity, warmth, energy, caution;
    }

    [Serializable]
    public sealed class StoryOutcome
    {
        public string choiceId, arc, title, description, chosenLabel, ending, influence, setting;
        public int chapter, coins, bond, xp;
        public PersonalityScores traitDelta;
    }

    [Serializable]
    public sealed class DailyRoutine
    {
        public string date;
        public bool attended, claimed, ready;
        public int attendanceXp, attendanceFeed, questXp, questRareFeed, questCoins;
        public RoutineTask[] tasks;
    }

    [Serializable]
    public sealed class RoutineTask
    {
        public string command, label;
        public int progress, target;
        public bool complete;
    }

    [Serializable]
    public sealed class DungeonEntry
    {
        public string id, bossElement, nextRewardId;
        public bool discovered, cleared;
        public int roomCount;
        public double expiresAt;
    }

    [Serializable]
    public sealed class ExpeditionState
    {
        public DungeonField field;
        public string eventTitle, eventDetail;
        public string id, dungeonId, choiceId, phase, eventName, bossElement;
        public int roomIndex, roomCount;
        public float hp, maxHp;
    }

    [Serializable]
    public sealed class DungeonRun
    {
        public int feedDelta, rareFeed;
        public string id, dungeonId, outcome, roomKind, enemy, choice, itemId, itemName, itemRarity, bossElement;
        public int roomIndex, roomCount, coins;
        public bool complete, itemIsRare;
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
