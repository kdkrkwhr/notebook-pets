using System;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    internal sealed class NotebookTheme
    {
        internal readonly string Id, English, Korean;
        internal readonly HudPalette Hud;
        internal readonly Color Page, Paper, Grid, Frame, Ink, Muted, Accent, Gold;
        internal readonly Color Surface, Hover, Selection, Action, ActionHover, ActionInk, DangerSurface, DangerInk;
        internal string Name => GameLanguage.Text(Korean, English);

        private NotebookTheme(JToken entry)
        {
            Id = (string)entry["id"];
            English = (string)entry["en"];
            Korean = (string)entry["ko"];
            var colors = entry["colors"];
            Color Read(string key)
            {
                if (!ColorUtility.TryParseHtmlString((string)colors[key], out var color))
                    throw new InvalidDataException($"Invalid notebook theme color {Id}/{key}");
                return color;
            }
            Page = Read("page");
            Paper = Read("paper");
            Grid = Read("grid");
            Frame = Read("frame");
            Ink = Read("ink");
            Muted = Read("muted");
            Accent = Read("green");
            Gold = Read("gold");
            Surface = Read("surface");
            Hover = Read("hover");
            Selection = Read("user-surface");
            Action = Read("action");
            ActionHover = Read("action-hover");
            ActionInk = Read("action-ink");
            DangerSurface = Read("danger-surface");
            DangerInk = Read("danger-ink");
            Hud = new HudPalette(this);
        }

        internal static NotebookTheme[] All { get; private set; }
        internal static NotebookTheme Current { get; private set; }
        private static string preferenceKey;
        private const string DefaultId = "night";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            var entries = JArray.Parse(Resources.Load<TextAsset>("NotebookThemes").text);
            All = new NotebookTheme[entries.Count];
            for (int i = 0; i < All.Length; i++) All[i] = new NotebookTheme(entries[i]);
            preferenceKey = "atelier.notebook-theme.v1";
            string profile = Environment.GetEnvironmentVariable("NOTEBUDDY_UNITY_STORE");
            if (!string.IsNullOrEmpty(profile)) preferenceKey += "." + Hash128.Compute(Path.GetFullPath(profile));
            string id = PlayerPrefs.GetString(preferenceKey, DefaultId);
            Current = Array.Find(All, p => p.Id == id) ?? Array.Find(All, p => p.Id == DefaultId);
        }

        internal void Select()
        {
            if (this == Current) return;
            Current = this;
            PlayerPrefs.SetString(preferenceKey, Id);
            PlayerPrefs.Save();
        }
    }
}
