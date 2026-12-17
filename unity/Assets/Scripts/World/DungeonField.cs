using System;
using System.Text;

namespace NoteBuddy.UnityGame
{
    // Client prediction for engine/dungeon_field.py. No Unity time, physics or random
    // operations belong here. The service verifies inputs before persisting anything.
    [Serializable]
    public sealed class DungeonField
    {
        [Serializable]
        public class Point { public int x, z; }

        [Serializable]
        public sealed class Foe : Point
        {
            public int hp, maximum, role, delay, wind, warning, aimX, aimZ, radius, sequence;
            public bool awake;
        }

        public int version, tick, x, z, hp, maximum, startHp, trap, coins, feed, hit, harm;
        public int swing, pulse, dash, hurt, vx, vz;
        public string choice;
        public bool rest, boss, spring, done;
        public Point[] blocks;
        public Foe[] foes;

        internal const int Left=1, Right=2, Down=4, Up=8, Attack=16, Dash=32, Pulse=64, Use=128;
        internal const int LimitX=815, LimitZ=670, Gate=565, UseRange=165, Reach=315, Burst=415;
        internal const float Seconds = .05f;

        internal int Living
        {
            get { int n = 0; foreach (var e in foes) if (e.hp > 0) ++n; return n; }
        }
        internal bool Open => (!rest || spring) && Living == 0;
        internal bool AtSpring => rest && !spring && Distance(0,0) <= UseRange*UseRange;
        internal bool AtGate => Open && Distance(0,Gate) <= UseRange*UseRange;
        internal int Distance(int a, int b) => (x-a)*(x-a) + (z-b)*(z-b);
        private static bool Has(int input, int bit) => (input & bit) != 0;

        private bool Inside(int a, int b)
        {
            foreach (var p in blocks)
                if (Math.Abs(a-p.x) < 103 && Math.Abs(b-p.z) < 103) return true;
            return false;
        }

        private void Move(ref int x0, ref int z0, int dx, int dz)
        {
            int nextX = Math.Min(LimitX, Math.Max(-LimitX, x0+dx));
            int nextZ = Math.Min(LimitZ, Math.Max(-LimitZ, z0+dz));
            if (!Inside(nextX, z0)) x0 = nextX;
            if (!Inside(x0, nextZ)) z0 = nextZ;
        }

        private bool Clear(Foe e)
        {
            for (int i=1; i<11; ++i)
            {
                int a = x*(11-i) + e.x*i, b = z*(11-i) + e.z*i;
                foreach (var p in blocks)
                    if (Math.Abs(a-p.x*11) < 814 && Math.Abs(b-p.z*11) < 814) return false;
            }
            return true;
        }

        internal int InReach(int preferred = -1)
        {
            int best = -1, distance = Reach*Reach+1;
            for (int i=0; i<foes.Length; ++i)
            {
                var e = foes[i];
                int d = Distance(e.x,e.z);
                if (e.hp <= 0 || d > Reach*Reach || !Clear(e)) continue;
                if (i == preferred) return i;
                if (d < distance) { best = i; distance = d; }
            }
            return best;
        }

        private static void Hit(Foe e, int amount)
        {
            e.awake = true;
            e.hp = Math.Max(0, e.hp-amount);
            if (e.hp == 0) e.wind = 0;
        }

        private void Strike(int input)
        {
            if (Has(input,Pulse) && pulse == 0)
            {
                pulse = 64;
                swing = 6;
                foreach (var e in foes)
                    if (e.hp > 0 && Distance(e.x,e.z) <= Burst*Burst && Clear(e)) Hit(e, hit*5/2);
            }
            else if (Has(input,Attack) && swing == 0)
            {
                int index = InReach((input >> 8) - 1);
                swing = index < 0 ? 4 : 8;
                if (index >= 0) Hit(foes[index], hit);
            }
        }

        private void EnemyTurn(Foe e)
        {
            if (e.hp <= 0) return;
            int d = Distance(e.x,e.z);
            bool guardian = e.role == 2;
            if (!e.awake)
            {
                int notice = guardian ? 610 : 508;
                if (d > notice*notice) return;
                e.awake = true;
            }
            if (e.wind > 0)
            {
                if (--e.wind == 0)
                {
                    if (hurt == 0 && dash <= 18 && Distance(e.aimX,e.aimZ) <= e.radius*e.radius)
                    {
                        hp = Math.Max(0,hp-harm);
                        hurt = 11;
                    }
                    e.delay = guardian ? 10 : 22;
                }
                return;
            }
            if (e.delay > 0) --e.delay;
            bool rage = guardian && e.hp*2 <= e.maximum;
            bool caster = e.role == 1 || (guardian && e.sequence != 1);
            int reach = caster ? 550 : guardian ? 182 : 135;
            if (d <= reach*reach && Clear(e))
            {
                if (e.delay == 0)
                {
                    e.aimX = caster ? x : e.x;
                    e.aimZ = caster ? z : e.z;
                    e.radius = caster ? (rage ? 222 : 183) : guardian ? 308 : 205;
                    e.warning = e.wind = rage ? 11 : guardian ? 15 : caster ? 16 : 13;
                    e.sequence = (e.sequence+1)%3;
                }
                return;
            }
            int speed = rage ? 11 : guardian ? 9 : 7;
            int oldX = e.x, oldZ = e.z, dx = x-e.x, dz = z-e.z;
            int norm = Math.Max(1,(int)Math.Sqrt(d));
            Move(ref e.x, ref e.z, dx*speed/norm, dz*speed/norm);
            if (e.x == oldX && e.z == oldZ)
            {
                if (Math.Abs(dx) > Math.Abs(dz)) Move(ref e.x, ref e.z, 0, dz >= 0 ? speed : -speed);
                else Move(ref e.x, ref e.z, dx >= 0 ? speed : -speed, 0);
            }
        }

        internal void Step(int input)
        {
            if (done) return;
            ++tick;
            if (swing > 0) --swing;
            if (pulse > 0) --pulse;
            if (dash > 0) --dash;
            if (hurt > 0) --hurt;
            int dx = (Has(input,Right)?1:0) - (Has(input,Left)?1:0);
            int dz = (Has(input,Up)?1:0) - (Has(input,Down)?1:0);
            if (Has(input,Dash) && dash == 0)
            {
                dash = 26;
                int speed = dx*dz != 0 ? 43 : 61;
                vx = dx*speed;
                vz = (dx == 0 && dz == 0 ? -1 : dz)*speed;
            }
            if (dash > 22) Move(ref x,ref z,vx,vz);
            else
            {
                int speed = dx*dz != 0 ? 16 : 22;
                Move(ref x,ref z,dx*speed,dz*speed);
            }
            if (Living > 0)
            {
                if (dash <= 22) Strike(input);
                foreach (var e in foes) EnemyTurn(e);
            }
            if (hp <= 0) done = true;
            else if (Has(input,Use))
            {
                if (AtSpring)
                {
                    spring = true;
                    hp = Math.Min(maximum,hp + maximum/(choice=="safe" ? 2 : 5));
                }
                else if (AtGate) done = true;
            }
        }
    }

    // Upload only motion and button masks. Long rooms are split at a checkpoint.
    internal sealed class DungeonInputTape
    {
        private const int MaxTicks = 2400;
        private readonly ushort[] words = new ushort[MaxTicks];
        private int count;
        internal int Length { get; private set; }
        internal bool Full => Length >= MaxTicks;

        internal void Append(int input)
        {
            if (Full || input < 0 || input > 1023) throw new ArgumentOutOfRangeException(nameof(input));
            if (count > 0 && words[count-1] >> 6 == input && (words[count-1] & 63) < 63)
                ++words[count-1];
            else words[count++] = (ushort)(input << 6);
            ++Length;
        }

        internal void Clear() => count = Length = 0;

        internal string Encode()
        {
            var text = new StringBuilder(count*4);
            for (int i=0; i<count; ++i) text.Append(words[i].ToString("x4"));
            return text.ToString();
        }
    }
}
