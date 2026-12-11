namespace NoteBuddy.UnityGame
{
    public static class SaveDataGuard
    {
        public const int SupportedVersion = 1;

        // The local service owns SQLite validation, backups and restoration.
        // Only expose an opened notebook the installed player can interpret.
        public static void CheckOpenedNotebook(string operation, GameReply reply)
        {
            if (!reply.ok || (operation != "load" && operation != "lab-open")) return;
            if (reply.saveSchemaVersion == SupportedVersion) return;
            reply.ok = false;
            reply.error = GameLanguage.Text("공책의 저장 버전을 확인할 수 없어요. 게임과 로컬 도구의 설치 버전을 확인해 주세요.", "This notebook uses an unrecognized save format. Check the game and BuddyService versions.");
        }
    }
}
