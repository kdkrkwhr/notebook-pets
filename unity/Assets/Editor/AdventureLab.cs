using UnityEditor;

namespace NoteBuddy.Editor
{
    public static class AdventureLab
    {
        private const string MenuPath = "NoteBuddy/성장·던전 테스트 공책";
        public const string SessionKey = "NoteBuddy.AdventureLab";

        [MenuItem(MenuPath)]
        private static void Toggle() => SessionState.SetBool(SessionKey, !SessionState.GetBool(SessionKey, false));

        [MenuItem(MenuPath, true)]
        private static bool Validate()
        {
            Menu.SetChecked(MenuPath, SessionState.GetBool(SessionKey, false));
            return !EditorApplication.isPlayingOrWillChangePlaymode;
        }
    }
}
