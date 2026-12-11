using System;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    public static class GameLanguage
    {
        private static string preferenceKey;
        private static volatile bool english;
        public static event Action Changed;
        public static bool English => english;
        public static string Code => english ? "en" : "ko";
        public static string Text(string korean, string englishText) => english ? englishText : korean;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            // QA notebooks have their own preferences, just as they have their own saved drawings.
            string profile = Environment.GetEnvironmentVariable("NOTEBUDDY_UNITY_STORE");
            preferenceKey = "atelier.language.v1";
            if (!string.IsNullOrEmpty(profile))
                preferenceKey += "." + Hash128.Compute(System.IO.Path.GetFullPath(profile));
            string choice = PlayerPrefs.GetString(preferenceKey, "");
            english = choice == "en" || (choice != "ko" && Application.systemLanguage != SystemLanguage.Korean);
        }

        public static void SetEnglish(bool value)
        {
            english = value;
            PlayerPrefs.SetString(preferenceKey, Code);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
