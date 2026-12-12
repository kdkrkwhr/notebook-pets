using UnityEngine;

namespace NoteBuddy.UnityGame
{
    // Three weights plus the remainder for noon. The all-zero default is the
    // authored midday look, including during the first frame of initialization.
    internal readonly struct AtelierDaylight
    {
        private readonly float morning, dusk, night;
        internal float LanternGlow => .14f*morning + .55f*dusk + night;
        internal float Night => night;
        internal float SunIntensity => 1f - .06f*morning - .14f*dusk - .42f*night;
        internal float ExposureOffset => .04f*morning - .09f*dusk - .57f*night;
        internal float ShadowStrength => .68f - .1f*morning + .06f*dusk - .27f*night;
        internal float WindowIntensity => 1f + .12f*morning - .18f*dusk - .72f*night;
        internal Quaternion SunOffset => Quaternion.Euler(-9*morning - 16*dusk - 5*night, -39*morning + 41*dusk + 57*night, 0);
        internal Color GradeTint => Mix(new Color(1f,.976f,.95f), Color.white, new Color(1f,.93f,.84f), new Color(.78f,.87f,1f));
        internal Color SunTint => Mix(new Color(1f,.87f,.72f), Color.white, new Color(1f,.68f,.45f), new Color(.63f,.75f,1f));
        internal Color WindowTint => Mix(new Color(1f,.91f,.70f), new Color(1f,.82f,.58f), new Color(1f,.54f,.30f), new Color(.54f,.73f,1f));
        internal Color Ambient => Mix(new Color(.82f,.75f,.73f), new Color(.8f,.85f,.92f), new Color(.83f,.62f,.57f), new Color(.36f,.42f,.66f));
        internal Color Mist => Mix(new Color(.96f,.84f,.74f), new Color(.72f,.88f,.94f), new Color(.97f,.66f,.53f), new Color(.20f,.26f,.44f));

        private AtelierDaylight(float morning, float dusk, float night)
        {
            this.morning = morning;
            this.dusk = dusk;
            this.night = night;
        }

        internal Color Mix(Color dawn, Color day, Color sunset, Color moon) =>
            dawn * morning + day * (1f - morning - dusk - night) + sunset * dusk + moon * night;

        internal static AtelierDaylight Blend(AtelierDaylight start, AtelierDaylight end, float t)
        {
            float u = Mathf.SmoothStep(0, 1, t);
            return new AtelierDaylight(Mathf.Lerp(start.morning, end.morning, u),
                Mathf.Lerp(start.dusk, end.dusk, u), Mathf.Lerp(start.night, end.night, u));
        }

        internal static AtelierDaylight At(float hour)
        {
            var moon = new AtelierDaylight(0, 0, 1);
            var dawn = new AtelierDaylight(1, 0, 0);
            var sunset = new AtelierDaylight(0, 1, 0);
            hour = Mathf.Repeat(hour, 24f);
            if (hour <= 5f || hour >= 20f) return moon;
            if (hour < 7f) return Blend(moon, dawn, Mathf.InverseLerp(5, 7, hour));
            if (hour < 10f) return Blend(dawn, default, Mathf.InverseLerp(7, 10, hour));
            if (hour <= 16.5f) return default;
            if (hour < 18.25f) return Blend(default, sunset, Mathf.InverseLerp(16.5f, 18.25f, hour));
            return Blend(sunset, moon, Mathf.InverseLerp(18.25f, 20, hour));
        }
    }
}
