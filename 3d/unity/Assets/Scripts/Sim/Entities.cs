// Crimson Vigil 3D: simulation entities. Positions are in "game pixels" on a 2D plane, exactly as in
// the browser version; the Unity view maps (x, y) to world (x, 0, -y) / 32.
using System.Collections.Generic;

namespace CrimsonVigil
{
    public sealed class Player
    {
        public float x, y, r = 12, hp = 100, maxHp = 100, faceX = 1, dirX = 1, dirY;
        public bool moving;
        public float flash, anim, invuln, hurtCD;
        public int revivals;
    }

    public sealed class BossState
    {
        public string mode = "chase";
        public float t = 3, nova = 3, dx, dy;
        public bool sum1, sum2;
    }

    public sealed class Enemy : IMortal
    {
        public int id;
        public string type;
        public EnemyDef def;
        public float x, y, hp, maxHp, r, speed, dmg;
        public int xp;
        public float kvx, kvy, kbT, flash, atkCD, slowT, anim, face = 1, phase, shotT, scale = 1;
        public float vx, vy, life;
        public bool elite, isBoss, noDrop, dead;
        public Behavior behavior;
        public BossState bs;
        public readonly Dictionary<int, float> hc = new Dictionary<int, float>();
        public object View;
        public bool Dead => dead;
    }

    public enum ProjKind { Bolt, Dagger, Axe, Flask }

    public sealed class PoolSpec
    {
        public float dmg, R, dur;
        public bool slow, seek;
    }

    public sealed class Projectile : IMortal
    {
        public ProjKind kind;
        public WeaponInst w;
        public float x, y, vx, vy, sp, r, dmg, life, maxLife, kb, homing, rot, gravity, spin, scale = 1;
        public int pierce;
        public bool evolved, dead;
        public readonly List<int> hits = new List<int>();
        // flask flight
        public float sx, sy, tx, ty, t, flight, arc;
        public PoolSpec pool;
        // homing
        public float ht;
        public Enemy target;
        public object View;
        public bool Dead => dead;
    }

    public sealed class Pool : IMortal
    {
        public float x, y, R, life, max, tick, dmg, seed;
        public WeaponInst w;
        public bool slow, seek, evolved, dead;
        public object View;
        public bool Dead => dead;
    }

    public sealed class EnemyShot : IMortal
    {
        public float x, y, vx, vy, r, dmg, life;
        public bool big, dead;
        public string src;
        public object View;
        public bool Dead => dead;
    }

    public sealed class Gem : IMortal
    {
        public float x, y, v, t;
        public bool big, mag, dead;
        public object View;
        public bool Dead => dead;
    }

    public enum PickupType { Heart, Coin, Bag, Magnet, Star, Chest }

    public sealed class Pickup : IMortal
    {
        public PickupType type;
        public float x, y, t;
        public bool mag, dead;
        public object View;
        public bool Dead => dead;
    }

    public sealed class Brazier : IMortal
    {
        public float x, y, anim;
        public bool dead;
        public object View;
        public bool Dead => dead;
    }

    public enum FxKind { Slash, Strike, Arc }

    public sealed class Effect : IMortal
    {
        public FxKind kind;
        public float x, y, x2, y2, ox, oy, dir, W, H, R, t, life, seed;
        public bool evolved, dead;
        public object View;
        public bool Dead => dead;
    }

    public sealed class Orb { public float x, y; }

    // Per-weapon runtime state shared by every behaviour.
    public sealed class WeaponState
    {
        public int queue, i, n;
        public float qt, side;
        public List<Enemy> targets;
        // orbit
        public List<Orb> orbs;
        public bool active;
        public float fade, ang, left, R, rr;
        // aura
        public float pulse, spin;
    }

    public sealed class WeaponInst
    {
        public int uid;
        public string id;
        public WeaponDef def;
        public int level = 1;
        public float timer = 0.4f, dmgDone, since;
        public int kills;
        public WeaponState state = new WeaponState();
        public WStats st;
        public bool dirty = true;
    }

    public sealed class PassiveInst
    {
        public string id;
        public PassiveDef def;
        public int level = 1;
    }

    public sealed class Option
    {
        public string kind, id, name, icon, desc, hint, from;
        public bool isNew;
        public int level;
        public float weight;
    }

    public sealed class ChestResult
    {
        public List<Option> rewards = new List<Option>();
        public int gold;
    }

    public sealed class WeaponSummary
    {
        public string name, icon;
        public int level, max, kills;
        public bool evolved;
        public float dmg, dps;
    }

    public sealed class RunResult
    {
        public bool victory;
        public float time;
        public int kills, level, gold, bonus;
        public string slainBy;
        public List<WeaponSummary> weapons = new List<WeaponSummary>();
        public List<PassiveInst> passives = new List<PassiveInst>();
        public HunterDef hunter;
    }

    public sealed class StatBlock
    {
        public int maxHp;
        public float recovery, armor, moveSpeed, might, area, speed, duration, amount, cooldown, luck, growth, magnet, greed;
        public int revival, reroll;
    }

    // Everything the simulation wants to tell the presentation layer.
    public interface IGameHooks
    {
        void Sound(string name);
        void Burst(float x, float y, string color, int n);
        void Particle(float x, float y, string color, float life, float size);
        void Text(float x, float y, string text, string color, bool important);
        void Banner(string text, bool big);
        void LevelUp(List<Option> options);
        void Chest(ChestResult result);
        void End(RunResult result);
        void BossSpawned(Enemy boss);
    }

    public class NullHooks : IGameHooks
    {
        public virtual void Sound(string name) { }
        public virtual void Burst(float x, float y, string color, int n) { }
        public virtual void Particle(float x, float y, string color, float life, float size) { }
        public virtual void Text(float x, float y, string text, string color, bool important) { }
        public virtual void Banner(string text, bool big) { }
        public virtual void LevelUp(List<Option> options) { }
        public virtual void Chest(ChestResult result) { }
        public virtual void End(RunResult result) { }
        public virtual void BossSpawned(Enemy boss) { }
    }
}
