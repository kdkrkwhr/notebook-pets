using UnityEngine;

namespace NoteBuddy.UnityGame
{
    // One resolved sample for all three consumers. Only HideoutWorld owns the
    // clock and the transition, even when a zone is loaded halfway through it.
    internal readonly struct AtelierWorldTheme
    {
        internal readonly string Id;
        internal readonly AtelierDaylight Light;
        internal readonly Color High, Middle, Low, Sun, Filter, Lantern, Ground;
        internal readonly float Exposure, Glow;

        internal static float Hour(string id, float local, float preview) =>
            preview >= 0 ? preview : id == "night" ? 23f : local;

        private static Color Rgb(uint rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        internal static AtelierWorldTheme At(string id, AtelierDaylight time, bool preview = false)
        {
            // Noon inks, followed by the tint of skylight, bounce and lamps.
            switch (id)
            {
                case "night": return new AtelierWorldTheme(id, time, 0x759acb, 0xd8ddd9, 0x8197be,
                    0xf3f3ff, 0xfff6ff, 0xffa949, .39f * time.Night);
                case "icekingdom": return new AtelierWorldTheme(id, time, 0x458cbc, 0xd4fff9, 0x85b9dc,
                    0xcdeaff, 0xe4f8ff, 0xffcd87, .21f);
                case "hellgate": return new AtelierWorldTheme(id, time, 0x462142, 0xff8d56, 0x4a2339,
                    0xffaf8b, 0xffdfd7, 0xff6031, -.16f, preview ? 0 : .56f);
                case "dreamforest": return new AtelierWorldTheme(id, time, 0x8f65ae, 0xd2ebdd, 0x32526a,
                    0xe3c8ff, 0xf6efff, 0xcff987, -.05f, preview ? 0 : .30f);
                case "sunkenpalace": return new AtelierWorldTheme(id, time, 0x80dce6, 0x408aa9, 0x10274b,
                    0x97defb, 0xd7efff, 0x70efed, -.01f, preview ? 0 : .32f);
                case "clockworkcity": return new AtelierWorldTheme(id, time, 0x9d6853, 0xffdf9a, 0x88594a,
                    0xffd89b, 0xffeddc, 0xffae47, .07f, preview ? 0 : .44f);
                default: return new AtelierWorldTheme("notebook", time, 0x94bcd2, 0xffebc6, 0xb6b896,
                    0xffffff, 0xffffff, 0xffc669, 0);
            }
        }

        private AtelierWorldTheme(string id, AtelierDaylight light, uint high, uint middle, uint low,
            uint sun, uint filter, uint lantern, float exposure, float minGlow = 0)
        {
            Id = id;
            Light = light;
            bool sky = id == "night" || id == "notebook";
            Color Ink(uint rgb, uint dawn, uint dusk, uint midnight)
            {
                var day = Rgb(rgb);
                return light.Mix(Color.Lerp(day, Rgb(dawn), sky ? .86f : .27f), day,
                    Color.Lerp(day, Rgb(dusk), sky ? .96f : .36f),
                    sky ? Rgb(midnight) : Color.Lerp(day, Rgb(midnight), .40f));
            }
            High = Ink(high, 0xa5a1ce, 0x77619b, 0x43366d);
            Middle = Ink(middle, 0xffd8ba, 0xffaf74, 0x779dd2);
            Low = Ink(low, 0xcbafaf, 0xb6687a, 0x383768);
            Sun = Rgb(sun);
            Filter = Rgb(filter);
            Lantern = Rgb(lantern);
            Glow = Mathf.Max(minGlow, light.LanternGlow);
            Exposure = exposure;
            Ground = id switch
            {
                "night" => new Color(.36f,.52f,.79f,.38f*light.Night),
                "icekingdom" => new Color(.92f,.98f,1f,.98f),
                "hellgate" => new Color(.37f,.23f,.33f,.88f),
                "dreamforest" => new Color(.18f,.60f,.56f,.69f),
                "sunkenpalace" => new Color(.16f,.51f,.61f,.80f),
                "clockworkcity" => new Color(.66f,.44f,.21f,.61f),
                _ => Color.clear
            };
        }

        private AtelierWorldTheme(AtelierWorldTheme from, AtelierWorldTheme to, float t)
        {
            Id = to.Id;
            Light = AtelierDaylight.Blend(from.Light, to.Light, t);
            float u = Mathf.SmoothStep(0, 1, t);
            High = Color.Lerp(from.High, to.High, u);
            Middle = Color.Lerp(from.Middle, to.Middle, u);
            Low = Color.Lerp(from.Low, to.Low, u);
            Sun = Color.Lerp(from.Sun, to.Sun, u);
            Filter = Color.Lerp(from.Filter, to.Filter, u);
            Lantern = Color.Lerp(from.Lantern, to.Lantern, u);
            Ground = Color.Lerp(from.Ground, to.Ground, u);
            Glow = Mathf.Lerp(from.Glow, to.Glow, u);
            Exposure = Mathf.Lerp(from.Exposure, to.Exposure, u);
        }

        internal static AtelierWorldTheme Blend(AtelierWorldTheme from, AtelierWorldTheme to, float t) =>
            t >= 1f ? to : new AtelierWorldTheme(from, to, t);
    }
}
