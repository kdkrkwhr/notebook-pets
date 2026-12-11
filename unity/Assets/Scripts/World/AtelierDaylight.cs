using UnityEngine;

namespace NoteBuddy.UnityGame
{
    internal readonly struct AtelierDaylight
    {
        private readonly float dusk, night;
        internal float LanternGlow => .55f*dusk + night;
        internal float SunIntensity => 1f - .17f*dusk - .43f*night;
        internal float ExposureOffset => -.12f*dusk - .60f*night;
        internal Color GradeTint => Mix(Color.white,new Color(1f,.94f,.87f),new Color(.78f,.87f,1f));
        internal float WindowIntensity => 1f - .22f*dusk - .76f*night;
        internal Color SunTint => Mix(Color.white, new Color(1f,.71f,.54f), new Color(.63f,.75f,1f));
        internal Color WindowTint => Mix(new Color(1f,.82f,.58f), new Color(1f,.54f,.30f), new Color(.54f,.73f,1f));

        private AtelierDaylight(float dusk, float night) { this.dusk=dusk; this.night=night; }

        private Color Mix(Color day, Color sunset, Color moon) =>
            day*(1f-dusk-night) + sunset*dusk + moon*night;

        internal static AtelierDaylight At(float hour)
        {
            hour = Mathf.Repeat(hour,24f);
            if (hour <= 5f || hour >= 20f) return new AtelierDaylight(0,1);
            if (hour < 6.5f)
            {
                float dawn = Mathf.SmoothStep(0,1,Mathf.InverseLerp(5,6.5f,hour));
                return new AtelierDaylight(dawn,1f-dawn);
            }
            if (hour < 8f) return new AtelierDaylight(1f-Mathf.SmoothStep(0,1,Mathf.InverseLerp(6.5f,8,hour)),0);
            if (hour <= 16.5f) return default;
            if (hour < 18.25f) return new AtelierDaylight(Mathf.SmoothStep(0,1,Mathf.InverseLerp(16.5f,18.25f,hour)),0);
            float night = Mathf.SmoothStep(0,1,Mathf.InverseLerp(18.25f,20f,hour));
            return new AtelierDaylight(1f-night,night);
        }
    }
}
