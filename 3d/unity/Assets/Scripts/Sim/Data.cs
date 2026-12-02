// Crimson Vigil 3D: game content. Mirrors src/data.js of the 2D version value for value.
using System.Collections.Generic;
using System.Linq;

namespace CrimsonVigil
{
    public enum Stat { MaxHp, Recovery, Armor, MoveSpeed, Might, Area, Speed, Duration, Amount, Cooldown, Luck, Growth, Magnet, Greed, Revival, Reroll }

    public enum WeaponKind { Bolt, Slash, Dagger, Orbit, Aura, Axe, Lightning, Flask }

    public enum Behavior { Chase, Flutter, Wraith, Shooter, Boss, Straight }

    public sealed class HunterDef
    {
        public string Id, Name, Title, Weapon, Perk, Accent;
        public int Cost;
        public (Stat stat, float v)[] Bonus;
        public string FullName => Name + " " + Title;
    }

    // Weapon stats. area/speed/duration are multipliers; the flags (homing...) are 0 or 1.
    public struct WStats
    {
        public float damage, cooldown, amount, area, speed, duration, pierce, knockback;
        public float homing, lifesteal, slow, chain, heal, seek, eternal;

        public void Add(string key, float v)
        {
            switch (key)
            {
                case "damage": damage += v; break;
                case "cooldown": cooldown += v; break;
                case "amount": amount += v; break;
                case "area": area += v; break;
                case "speed": speed += v; break;
                case "duration": duration += v; break;
                case "pierce": pierce += v; break;
                case "knockback": knockback += v; break;
            }
        }
    }

    public sealed class LevelDelta
    {
        public (string key, float v)[] Changes;
        public string Text;
    }

    public sealed class WeaponDef
    {
        public string Id, Name, Unit, Desc, EvolvePassive, EvolveInto;
        public WeaponKind Kind;
        public bool Evolved;
        public WStats Base;
        public LevelDelta[] Levels = new LevelDelta[0];
        public string Icon => Id;
        public int MaxLevel => Levels.Length > 0 ? Levels.Length + 1 : 1;
    }

    public sealed class PassiveDef
    {
        public string Id, Name, Desc;
        public Stat Stat;
        public float Per;
        public int Max;
        public string Icon => Id;
    }

    public sealed class EnemyDef
    {
        public string Id, Name, Blood;
        public float Hp, Speed, Dmg, R, Kb, Alpha = 1f;
        public int Xp;
        public Behavior Behavior = Behavior.Chase;
    }

    public sealed class Wave
    {
        public string[] Types;
        public float Rate;
        public int Cap;
        public string Elite, Event;
    }

    public sealed class ShopItem
    {
        public string Id, Name, Icon, Desc;
        public Stat Stat;
        public float Per;
        public int Max, Cost;
        public int Price(int rank) => (int)System.Math.Round(Cost * (rank + 1.0));
    }

    public static class Data
    {
        static (Stat, float)[] B(params (Stat, float)[] b) => b;
        static LevelDelta L(params (string, float)[] c) => new LevelDelta { Changes = c };
        static LevelDelta LT(string text, params (string, float)[] c) => new LevelDelta { Changes = c, Text = text };

        public static readonly HunterDef[] Hunters =
        {
            new HunterDef { Id = "mara", Name = "Mara", Title = "the Hexblade", Weapon = "hexbolt", Cost = 0, Bonus = B((Stat.Might, 0.1f)), Perk = "+10% damage", Accent = "#6a2c91" },
            new HunterDef { Id = "corvin", Name = "Corvin", Title = "the Gravedigger", Weapon = "scythe", Cost = 0, Bonus = B((Stat.MaxHp, 0.2f), (Stat.Armor, 1f)), Perk = "+20% max health, +1 armor", Accent = "#3d4a3a" },
            new HunterDef { Id = "ysolde", Name = "Ysolde", Title = "the Lamplighter", Weapon = "candles", Cost = 0, Bonus = B((Stat.Area, 0.1f), (Stat.Duration, 0.1f)), Perk = "+10% area, +10% duration", Accent = "#a4402a" },
            new HunterDef { Id = "wren", Name = "Sister Wren", Title = "of the Thorn", Weapon = "thorns", Cost = 350, Bonus = B((Stat.Recovery, 0.4f), (Stat.MaxHp, 0.1f)), Perk = "+0.4 HP/s recovery, +10% max health", Accent = "#2f5a34" },
            new HunterDef { Id = "tobiah", Name = "Tobiah", Title = "the Knife Juggler", Weapon = "daggers", Cost = 500, Bonus = B((Stat.MoveSpeed, 0.15f), (Stat.Speed, 0.1f)), Perk = "+15% move speed, +10% projectile speed", Accent = "#2a4a7a" },
            new HunterDef { Id = "brann", Name = "Brann", Title = "the Woodsman", Weapon = "axe", Cost = 700, Bonus = B((Stat.MaxHp, 0.3f), (Stat.Might, 0.05f)), Perk = "+30% max health, +5% damage", Accent = "#7a2a22" },
            new HunterDef { Id = "odile", Name = "Odile", Title = "the Stormcaller", Weapon = "bell", Cost = 900, Bonus = B((Stat.Cooldown, -0.08f), (Stat.Luck, 0.1f)), Perk = "-8% cooldown, +10% luck", Accent = "#3a5a9a" },
            new HunterDef { Id = "fen", Name = "Fen", Title = "the Alchemist", Weapon = "flask", Cost = 900, Bonus = B((Stat.Duration, 0.2f), (Stat.Growth, 0.05f)), Perk = "+20% duration, +5% experience", Accent = "#4a3a6a" },
        };

        public static HunterDef Hunter(string id) => Hunters.FirstOrDefault(h => h.Id == id) ?? Hunters[0];

        public static readonly Dictionary<string, WeaponDef> Weapons = BuildWeapons();

        static Dictionary<string, WeaponDef> BuildWeapons()
        {
            var list = new[]
            {
                new WeaponDef { Id = "hexbolt", Name = "Hex Bolt", Kind = WeaponKind.Bolt, Unit = "hex", Desc = "Fires a hex at the nearest enemy.",
                    Base = new WStats { damage = 10, cooldown = 1.1f, amount = 1, area = 1, speed = 1, duration = 1, pierce = 1, knockback = 1 },
                    Levels = new[] { L(("amount", 1)), L(("cooldown", -0.2f)), L(("amount", 1)), L(("damage", 10)), L(("amount", 1)), L(("pierce", 1)), L(("damage", 10)) },
                    EvolvePassive = "grimoire", EvolveInto = "hexstorm" },
                new WeaponDef { Id = "hexstorm", Name = "Hex Storm", Kind = WeaponKind.Bolt, Evolved = true, Desc = "Ceaseless homing hexes that tear through crowds.",
                    Base = new WStats { damage = 28, cooldown = 0.4f, amount = 4, area = 1.3f, speed = 1.25f, duration = 1, pierce = 3, knockback = 1, homing = 1 } },
                new WeaponDef { Id = "scythe", Name = "Grave Scythe", Kind = WeaponKind.Slash, Unit = "swing", Desc = "Reaps the ground in front of you.",
                    Base = new WStats { damage = 14, cooldown = 1.3f, amount = 1, area = 1, speed = 1, duration = 1, pierce = 999, knockback = 1.3f },
                    Levels = new[] { LT("Also reaps behind you.", ("amount", 1)), L(("damage", 5)), L(("damage", 5), ("area", 0.1f)), L(("damage", 5)), L(("damage", 5), ("area", 0.1f)), L(("damage", 5)), L(("damage", 5)) },
                    EvolvePassive = "chalice", EvolveInto = "reaper" },
                new WeaponDef { Id = "reaper", Name = "Reaper's Crescent", Kind = WeaponKind.Slash, Evolved = true, Desc = "Vast crescents that drain life from the fallen.",
                    Base = new WStats { damage = 42, cooldown = 1.0f, amount = 2, area = 1.5f, speed = 1, duration = 1, pierce = 999, knockback = 1.5f, lifesteal = 1 } },
                new WeaponDef { Id = "daggers", Name = "Silver Daggers", Kind = WeaponKind.Dagger, Unit = "dagger", Desc = "Hurls daggers in the direction you move.",
                    Base = new WStats { damage = 10, cooldown = 0.75f, amount = 1, area = 1, speed = 1, duration = 1, pierce = 1, knockback = 0.6f },
                    Levels = new[] { L(("amount", 1)), L(("amount", 1), ("damage", 3)), L(("amount", 1)), L(("pierce", 1)), L(("amount", 1)), L(("amount", 1), ("damage", 3)), L(("pierce", 1)) },
                    EvolvePassive = "boots", EvolveInto = "quicksilver" },
                new WeaponDef { Id = "quicksilver", Name = "Quicksilver Fan", Kind = WeaponKind.Dagger, Evolved = true, Desc = "An unending fan of piercing blades.",
                    Base = new WStats { damage = 15, cooldown = 0.32f, amount = 6, area = 1.2f, speed = 1.3f, duration = 1, pierce = 3, knockback = 0.6f } },
                new WeaponDef { Id = "candles", Name = "Warding Candles", Kind = WeaponKind.Orbit, Unit = "candle", Desc = "Holy flames circle around you.",
                    Base = new WStats { damage = 10, cooldown = 3, amount = 1, area = 1, speed = 1, duration = 1, pierce = 999, knockback = 1 },
                    Levels = new[] { L(("amount", 1)), L(("speed", 0.3f), ("area", 0.25f)), L(("duration", 0.5f), ("damage", 10)), L(("amount", 1)), L(("speed", 0.3f), ("area", 0.25f)), L(("duration", 0.5f), ("damage", 10)), L(("amount", 1)) },
                    EvolvePassive = "hourglass", EvolveInto = "vigil" },
                new WeaponDef { Id = "vigil", Name = "Eternal Vigil", Kind = WeaponKind.Orbit, Evolved = true, Desc = "Blue flames that never go out.",
                    Base = new WStats { damage = 22, cooldown = 1, amount = 5, area = 1.5f, speed = 1.6f, duration = 1, pierce = 999, knockback = 1.2f, eternal = 1 } },
                new WeaponDef { Id = "thorns", Name = "Thorn Aura", Kind = WeaponKind.Aura, Desc = "A ring of briars wounds anything nearby.",
                    Base = new WStats { damage = 7, cooldown = 0.9f, amount = 0, area = 1.15f, speed = 1, duration = 1, pierce = 999, knockback = 0.6f },
                    Levels = new[] { L(("area", 0.4f), ("damage", 2)), L(("cooldown", -0.1f), ("damage", 1)), L(("area", 0.2f), ("damage", 1)), L(("cooldown", -0.1f), ("damage", 2)), L(("area", 0.2f), ("damage", 1)), L(("cooldown", -0.1f), ("damage", 1)), L(("area", 0.2f), ("damage", 1)) },
                    EvolvePassive = "ironheart", EvolveInto = "bramble" },
                new WeaponDef { Id = "bramble", Name = "Bramble Sanctum", Kind = WeaponKind.Aura, Evolved = true, Desc = "A great thicket that slows foes and mends you.",
                    Base = new WStats { damage = 14, cooldown = 0.5f, amount = 0, area = 2.6f, speed = 1, duration = 1, pierce = 999, knockback = 0.4f, slow = 1, heal = 1 } },
                new WeaponDef { Id = "axe", Name = "Bone Axe", Kind = WeaponKind.Axe, Unit = "axe", Desc = "A heavy axe thrown in a high arc. Pierces.",
                    Base = new WStats { damage = 20, cooldown = 2.6f, amount = 1, area = 1, speed = 1, duration = 1, pierce = 3, knockback = 1 },
                    Levels = new[] { L(("amount", 1)), L(("damage", 20)), L(("pierce", 2)), L(("amount", 1)), L(("damage", 20)), L(("pierce", 2)), L(("damage", 20)) },
                    EvolvePassive = "ring", EvolveInto = "cleaver" },
                new WeaponDef { Id = "cleaver", Name = "Ancient Cleaver", Kind = WeaponKind.Axe, Evolved = true, Desc = "Colossal golden blades that pierce everything.",
                    Base = new WStats { damage = 55, cooldown = 1.6f, amount = 4, area = 1.6f, speed = 1.1f, duration = 1, pierce = 999, knockback = 1.2f } },
                new WeaponDef { Id = "bell", Name = "Storm Bell", Kind = WeaponKind.Lightning, Unit = "strike", Desc = "Calls lightning down on random enemies.",
                    Base = new WStats { damage = 15, cooldown = 3.4f, amount = 2, area = 1, speed = 1, duration = 1, pierce = 999, knockback = 0.3f },
                    Levels = new[] { L(("amount", 1)), L(("area", 0.4f), ("damage", 10)), L(("amount", 1)), L(("area", 0.4f), ("damage", 15)), L(("amount", 1)), L(("area", 0.4f), ("damage", 15)), L(("amount", 1)) },
                    EvolvePassive = "coin", EvolveInto = "choir" },
                new WeaponDef { Id = "choir", Name = "Thunder Choir", Kind = WeaponKind.Lightning, Evolved = true, Desc = "Chain lightning leaps from foe to foe.",
                    Base = new WStats { damage = 42, cooldown = 2.2f, amount = 6, area = 1.8f, speed = 1, duration = 1, pierce = 999, knockback = 0.3f, chain = 3 } },
                new WeaponDef { Id = "flask", Name = "Moonwell Flask", Kind = WeaponKind.Flask, Unit = "flask", Desc = "Shatters into a pool of burning moonwater.",
                    Base = new WStats { damage = 8, cooldown = 3.4f, amount = 1, area = 1, speed = 1, duration = 1, pierce = 999, knockback = 0 },
                    Levels = new[] { L(("amount", 1), ("area", 0.2f)), L(("damage", 6), ("duration", 0.3f)), L(("amount", 1), ("area", 0.2f)), L(("damage", 6), ("duration", 0.3f)), L(("amount", 1), ("area", 0.2f)), L(("damage", 6), ("duration", 0.3f)), L(("damage", 6), ("area", 0.2f)) },
                    EvolvePassive = "mirror", EvolveInto = "font" },
                new WeaponDef { Id = "font", Name = "Abyssal Font", Kind = WeaponKind.Flask, Evolved = true, Desc = "Pools of the abyss that hunt and slow.",
                    Base = new WStats { damage = 20, cooldown = 3, amount = 4, area = 1.8f, speed = 1, duration = 1.8f, pierce = 999, knockback = 0, slow = 1, seek = 1 } },
            };
            return list.ToDictionary(w => w.Id);
        }

        public static readonly string[] BaseWeapons = Weapons.Values.Where(w => !w.Evolved).Select(w => w.Id).ToArray();

        public static string DescribeLevel(WeaponDef def, int lvl)
        {
            var L = def.Levels[lvl - 2];
            if (L.Text != null) return L.Text;
            var parts = new List<string>();
            foreach (var (k, v) in L.Changes)
            {
                switch (k)
                {
                    case "damage": parts.Add("Base damage +" + v); break;
                    case "cooldown": parts.Add("Cooldown " + v + "s"); break;
                    case "amount": parts.Add("+" + v + " " + (def.Unit ?? "projectile")); break;
                    case "area": parts.Add("Area +" + System.Math.Round(v * 100) + "%"); break;
                    case "speed": parts.Add("Speed +" + System.Math.Round(v * 100) + "%"); break;
                    case "duration": parts.Add("Duration +" + System.Math.Round(v * 100) + "%"); break;
                    case "pierce": parts.Add("Pierces " + v + " more"); break;
                }
            }
            return string.Join(". ", parts) + ".";
        }

        public static readonly Dictionary<string, PassiveDef> Passives = new[]
        {
            new PassiveDef { Id = "whetstone", Name = "Whetstone", Stat = Stat.Might, Per = 0.1f, Max = 5, Desc = "Damage +10%." },
            new PassiveDef { Id = "grimoire", Name = "Grimoire of Haste", Stat = Stat.Cooldown, Per = -0.08f, Max = 5, Desc = "Weapon cooldowns -8%." },
            new PassiveDef { Id = "chalice", Name = "Blood Chalice", Stat = Stat.Recovery, Per = 0.2f, Max = 5, Desc = "Recover 0.2 HP per second." },
            new PassiveDef { Id = "boots", Name = "Swift Boots", Stat = Stat.MoveSpeed, Per = 0.1f, Max = 5, Desc = "Move speed +10%." },
            new PassiveDef { Id = "hourglass", Name = "Hourglass", Stat = Stat.Duration, Per = 0.1f, Max = 5, Desc = "Effect duration +10%." },
            new PassiveDef { Id = "ironheart", Name = "Iron Heart", Stat = Stat.MaxHp, Per = 0.2f, Max = 5, Desc = "Max health +20%." },
            new PassiveDef { Id = "ring", Name = "Giant's Ring", Stat = Stat.Area, Per = 0.1f, Max = 5, Desc = "Area of attacks +10%." },
            new PassiveDef { Id = "coin", Name = "Lucky Coin", Stat = Stat.Luck, Per = 0.1f, Max = 5, Desc = "Luck +10%. Better drops and choices." },
            new PassiveDef { Id = "mirror", Name = "Twin Mirror", Stat = Stat.Amount, Per = 1, Max = 2, Desc = "Weapons fire 1 extra projectile." },
            new PassiveDef { Id = "feather", Name = "Swallow Feather", Stat = Stat.Speed, Per = 0.1f, Max = 5, Desc = "Projectile speed +10%." },
            new PassiveDef { Id = "lodestone", Name = "Lodestone", Stat = Stat.Magnet, Per = 0.3f, Max = 5, Desc = "Pickup range +30%." },
            new PassiveDef { Id = "shroud", Name = "Iron Shroud", Stat = Stat.Armor, Per = 1, Max = 5, Desc = "Armor +1. Reduces damage taken." },
            new PassiveDef { Id = "eye", Name = "Sage's Eye", Stat = Stat.Growth, Per = 0.08f, Max = 5, Desc = "Experience gained +8%." },
        }.ToDictionary(p => p.Id);

        public static readonly string[] PassiveOrder = { "whetstone", "grimoire", "chalice", "boots", "hourglass", "ironheart", "ring", "coin", "mirror", "feather", "lodestone", "shroud", "eye" };

        public static readonly Dictionary<string, EnemyDef> Enemies = new[]
        {
            new EnemyDef { Id = "bat", Name = "Bat", Hp = 6, Speed = 92, Dmg = 4, Xp = 1, R = 10, Kb = 1.2f, Behavior = Behavior.Flutter, Blood = "#6a2a7e" },
            new EnemyDef { Id = "ghoul", Name = "Ghoul", Hp = 16, Speed = 52, Dmg = 6, Xp = 1, R = 13, Kb = 1, Blood = "#4e6a3a" },
            new EnemyDef { Id = "skeleton", Name = "Skeleton", Hp = 34, Speed = 62, Dmg = 8, Xp = 2, R = 13, Kb = 0.9f, Blood = "#d8d2c0" },
            new EnemyDef { Id = "wraith", Name = "Wraith", Hp = 28, Speed = 78, Dmg = 8, Xp = 2, R = 13, Kb = 0.6f, Behavior = Behavior.Wraith, Alpha = 0.78f, Blood = "#9fc4f0" },
            new EnemyDef { Id = "cultist", Name = "Cultist", Hp = 45, Speed = 50, Dmg = 8, Xp = 3, R = 13, Kb = 0.8f, Behavior = Behavior.Shooter, Blood = "#8a1424" },
            new EnemyDef { Id = "werewolf", Name = "Werewolf", Hp = 110, Speed = 94, Dmg = 11, Xp = 5, R = 16, Kb = 0.6f, Blood = "#8a1020" },
            new EnemyDef { Id = "golem", Name = "Moss Golem", Hp = 320, Speed = 38, Dmg = 15, Xp = 10, R = 19, Kb = 0.2f, Blood = "#7d7f8a" },
            new EnemyDef { Id = "boss", Name = "The Dusk Sovereign", Hp = 26000, Speed = 74, Dmg = 26, Xp = 0, R = 36, Kb = 0, Behavior = Behavior.Boss, Blood = "#c0283c" },
        }.ToDictionary(e => e.Id);

        static Wave W(float rate, int cap, string elite, string ev, params string[] types) => new Wave { Types = types, Rate = rate, Cap = cap, Elite = elite, Event = ev };

        // One entry per minute. Rate = spawns per second, Cap = max alive.
        public static readonly Wave[] Waves =
        {
            W(1.4f, 30, null, null, "bat", "ghoul"),
            W(2.4f, 60, null, null, "bat", "ghoul", "ghoul"),
            W(2.8f, 70, "ghoul", null, "ghoul", "skeleton"),
            W(3.4f, 90, null, "swarm", "bat", "skeleton", "skeleton"),
            W(3.8f, 110, null, null, "skeleton", "wraith"),
            W(4.2f, 125, "skeleton", null, "wraith", "cultist", "skeleton"),
            W(5.8f, 170, null, "ring", "ghoul", "cultist", "bat", "skeleton"),
            W(5.6f, 175, "cultist", null, "werewolf", "skeleton", "skeleton", "bat"),
            W(6.2f, 195, "werewolf", "swarm", "werewolf", "wraith", "cultist", "bat"),
            W(7.0f, 225, null, null, "golem", "bat", "ghoul", "werewolf"),
            W(7.4f, 240, "golem", "ring", "golem", "werewolf", "wraith", "skeleton"),
            W(8.4f, 270, "wraith", "swarm", "wraith", "cultist", "werewolf", "bat"),
            W(8.8f, 290, "werewolf", null, "golem", "werewolf", "skeleton", "wraith"),
            W(9.6f, 320, "golem", "ring", "werewolf", "wraith", "golem", "cultist"),
            W(10.5f, 350, "werewolf", "swarm", "golem", "werewolf", "cultist", "wraith", "bat"),
        };

        // Permanent upgrades bought with gold between runs.
        public static readonly ShopItem[] Shop =
        {
            new ShopItem { Id = "might", Name = "Might", Stat = Stat.Might, Per = 0.05f, Max = 5, Cost = 200, Icon = "whetstone", Desc = "+5% damage per rank." },
            new ShopItem { Id = "armor", Name = "Armor", Stat = Stat.Armor, Per = 1, Max = 3, Cost = 600, Icon = "shroud", Desc = "+1 armor per rank." },
            new ShopItem { Id = "maxhp", Name = "Max Health", Stat = Stat.MaxHp, Per = 0.1f, Max = 3, Cost = 200, Icon = "ironheart", Desc = "+10% max health per rank." },
            new ShopItem { Id = "recovery", Name = "Recovery", Stat = Stat.Recovery, Per = 0.1f, Max = 5, Cost = 200, Icon = "chalice", Desc = "+0.1 HP/s per rank." },
            new ShopItem { Id = "cooldown", Name = "Cooldown", Stat = Stat.Cooldown, Per = -0.025f, Max = 2, Cost = 900, Icon = "grimoire", Desc = "-2.5% cooldown per rank." },
            new ShopItem { Id = "area", Name = "Area", Stat = Stat.Area, Per = 0.05f, Max = 2, Cost = 300, Icon = "ring", Desc = "+5% area per rank." },
            new ShopItem { Id = "speed", Name = "Speed", Stat = Stat.Speed, Per = 0.1f, Max = 2, Cost = 300, Icon = "feather", Desc = "+10% projectile speed per rank." },
            new ShopItem { Id = "duration", Name = "Duration", Stat = Stat.Duration, Per = 0.15f, Max = 2, Cost = 300, Icon = "hourglass", Desc = "+15% duration per rank." },
            new ShopItem { Id = "amount", Name = "Amount", Stat = Stat.Amount, Per = 1, Max = 1, Cost = 2500, Icon = "mirror", Desc = "+1 projectile." },
            new ShopItem { Id = "move", Name = "Move Speed", Stat = Stat.MoveSpeed, Per = 0.05f, Max = 2, Cost = 300, Icon = "boots", Desc = "+5% move speed per rank." },
            new ShopItem { Id = "magnet", Name = "Magnet", Stat = Stat.Magnet, Per = 0.25f, Max = 2, Cost = 300, Icon = "lodestone", Desc = "+25% pickup range per rank." },
            new ShopItem { Id = "luck", Name = "Luck", Stat = Stat.Luck, Per = 0.1f, Max = 3, Cost = 600, Icon = "coin", Desc = "+10% luck per rank." },
            new ShopItem { Id = "growth", Name = "Growth", Stat = Stat.Growth, Per = 0.03f, Max = 5, Cost = 900, Icon = "eye", Desc = "+3% experience per rank." },
            new ShopItem { Id = "greed", Name = "Greed", Stat = Stat.Greed, Per = 0.1f, Max = 5, Cost = 200, Icon = "goldbag", Desc = "+10% gold per rank." },
            new ShopItem { Id = "revival", Name = "Revival", Stat = Stat.Revival, Per = 1, Max = 1, Cost = 1500, Icon = "revival", Desc = "Rise once at half health." },
            new ShopItem { Id = "reroll", Name = "Reroll", Stat = Stat.Reroll, Per = 1, Max = 3, Cost = 500, Icon = "dice", Desc = "+1 level-up reroll per run." },
        };
    }
}
