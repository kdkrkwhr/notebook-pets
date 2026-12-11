using System;
using System.Collections.Generic;
using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private Vector2 routineScroll;

        private static string RoutineRewards(int xp, int feed, int rareFeed, int coins)
        {
            var rewards = new List<string>();
            if (xp > 0) rewards.Add(GameLanguage.Text($"경험치 +{xp}", $"XP +{xp}"));
            if (feed > 0) rewards.Add(GameLanguage.Text($"사료 {feed}개", $"Food ×{feed}"));
            if (rareFeed > 0) rewards.Add(GameLanguage.Text($"맛있는 사료 {rareFeed}개", $"Tasty food ×{rareFeed}"));
            if (coins > 0) rewards.Add(GameLanguage.Text($"코인 +{coins}", $"Coins +{coins}"));
            return string.Join("   ·   ", rewards);
        }

        private void DrawDailyRoutine()
        {
            Rect pageArea = GrowthPage(GameLanguage.Text("오늘의 일과", "Daily Routine"), "routine.back");
            if (adventurePanel != "routine") return;
            var daily = record?.adventure?.daily;
            if (daily == null || string.IsNullOrEmpty(daily.date))
            {
                ink.Text(pageArea, AdventureBusy ? GameLanguage.Text("오늘의 공책을 펼치는 중…", "Opening today's journal…") : GameLanguage.Text("오늘의 일과를 불러오지 못했어요.", "Couldn't load today's routine."),
                    16, Dim, anchor:TextAnchor.UpperCenter);
                return;
            }
            float viewportWidth = Mathf.Min(760, pageArea.width);
            var area = new Rect(pageArea.center.x - viewportWidth / 2, pageArea.y, viewportWidth, pageArea.height);
            float w = area.width - 18, textW = w - 36;
            var tasks = daily.tasks ?? Array.Empty<RoutineTask>();
            string attendanceReward = GameLanguage.Text("기본 보상   ", "Base reward   ·   ") + RoutineRewards(daily.attendanceXp, daily.attendanceFeed, 0, 0);
            string questReward = GameLanguage.Text("기본 보상   ", "Base reward   ·   ") + RoutineRewards(daily.questXp, 0, daily.questRareFeed, daily.questCoins);
            const float cardTop = 47, taskHeight = 57;
            float attendanceH = 103 + GrowthTextHeight(attendanceReward, textW, 15);
            float questTop = cardTop + attendanceH + 13;
            float questH = 123 + taskHeight * tasks.Length + GrowthTextHeight(questReward, textW, 15);
            float detailY = questTop + questH + 8;
            string notice = AdventureBusy ? GameLanguage.Text("공책에 기록하는 중…", "Saving to your notebook…") : adventureNotice;
            float noticeH = GrowthTextHeight(notice, w - 6, 14);
            var previousOffset = registrationOffset;
            routineScroll = GUI.BeginScrollView(area, routineScroll,
                new Rect(0, 0, w, Mathf.Max(area.height, detailY + noticeH + 5)), false, false);
            registrationOffset = previousOffset + area.position - routineScroll;
            ink.Text(new Rect(2, 0, w, 34), GameLanguage.Text(daily.date.Replace("-", ". ") + "   ·   한국 시간", daily.date + "   ·   Korea Standard Time"), 16, Green, true);
            Frame(new Rect(0, cardTop, w, attendanceH), Line, Paper, 10);
            float x = 17;
            ink.Text(new Rect(x, cardTop + 9, textW, 31), GameLanguage.Text("출석", "Daily check-in"), 21, Forest, true, true);
            float rewardH = GrowthTextHeight(attendanceReward, textW, 15);
            ink.Text(new Rect(x, cardTop + 42, textW, rewardH), attendanceReward, 15, Dim, wrap:true);
            if (Action("routine.attendance", new Rect(x, cardTop + attendanceH - 46, textW, 34),
                daily.attended ? GameLanguage.Text("오늘 출석 완료", "Checked in today") : GameLanguage.Text("출석하고 보상 받기", "Check in and claim reward"), !AdventureBusy && !daily.attended, primary:!daily.attended))
                RunAdventure("attendance", day:daily.date);

            Frame(new Rect(0, questTop, w, questH), Line, Paper, 10);
            int completed = Array.FindAll(tasks, task => task != null && task.complete).Length;
            ink.Text(new Rect(x, questTop + 9, textW - 86, 32), GameLanguage.Text("일일 퀘스트", "Daily quests"), 21, Forest, true, true);
            ink.Text(new Rect(w - 118, questTop + 9, 100, 32), GameLanguage.Text($"{completed} / {tasks.Length} 완료", $"{completed} / {tasks.Length} done"),
                14, daily.ready || daily.claimed ? Green : Dim, true, anchor:TextAnchor.MiddleRight);
            float row = questTop + 47;
            foreach (var task in tasks)
            {
                if (task == null) continue;
                var circle = new Rect(x, row + 8, 22, 22);
                Frame(circle, task.complete ? Green : DarkLine, task.complete ? Green : Paper, 11);
                if (task.complete) Fill(Inset(circle, 7), Paper, 4);
                ink.Text(new Rect(x + 33, row, textW - 128, 32), task.label, 16, Ink, true);
                string counter = GameLanguage.Text($"{task.progress} / {task.target}회", $"{task.progress} / {task.target}");
                ink.Text(new Rect(w - 118, row, 100, 32), counter, 15, task.complete ? Green : Dim, anchor:TextAnchor.MiddleRight);
                var line = new Rect(x + 33, row + 34, textW - 33, 5);
                Fill(line, Sage, 3);
                line.width *= task.target > 0 ? Mathf.Clamp01((float)task.progress / task.target) : 0;
                Fill(line, task.complete ? Green : Amber, 3);
                row += taskHeight;
            }
            Fill(new Rect(x, row, textW, 1), Line);
            row += 8;
            rewardH = GrowthTextHeight(questReward, textW, 15);
            ink.Text(new Rect(x, row, textW, rewardH), questReward, 15, Dim, wrap:true);
            string label = daily.claimed ? GameLanguage.Text("오늘의 보상 수령 완료", "Today's reward claimed") : daily.ready ? GameLanguage.Text("퀘스트 보상 받기", "Claim quest reward") : GameLanguage.Text("일과를 모두 마치면 보상을 받아요", "Finish all quests to claim your reward");
            if (Action("routine.claimquest", new Rect(x, questTop + questH - 47, textW, 35), label,
                !AdventureBusy && daily.ready && !daily.claimed, primary:daily.ready && !daily.claimed))
                RunAdventure("claimquest", day:daily.date);
            if (noticeH > 0) ink.Text(new Rect(3, detailY, w - 6, noticeH), notice, 14, Green, wrap:true);
            GUI.EndScrollView();
            registrationOffset = previousOffset;
        }
    }
}
