using System;
using System.Collections.Generic;
using NutriMind.Network;
using UnityEngine;

namespace NutriMind.Core
{
    [Serializable]
    public class LeaderboardEntry
    {
        public string studentId;
        public string displayName;
        public int grade;
        public int points;
        public int level;
        public string rankTitle;
        public bool isCurrentUser;
    }

    /// <summary>
    /// Provides leaderboard rankings. Currently uses mock classmates merged with the active
    /// student's live score; replace GetLeaderboard() with an ApiClient call when backend is ready.
    /// </summary>
    public static class LeaderboardService
    {
        public static void GetLeaderboard(Action<List<LeaderboardEntry>> onComplete)
        {
            if (onComplete == null) return;

            // TODO: When backend leaderboard endpoint is ready, fetch via ApiClient and invoke onComplete.
            var entries = BuildMockEntries();
            MergeCurrentPlayer(entries);

            entries.Sort((a, b) =>
            {
                int cmp = b.points.CompareTo(a.points);
                if (cmp != 0) return cmp;
                return b.level.CompareTo(a.level);
            });

            onComplete(entries);
        }

        static List<LeaderboardEntry> BuildMockEntries()
        {
            return new List<LeaderboardEntry>
            {
                CreateMock("mock_1", "Maya Santos", 5, 420),
                CreateMock("mock_2", "Liam Reyes", 5, 345),
                CreateMock("mock_3", "Sofia Cruz", 6, 290),
                CreateMock("mock_4", "Noah Mendoza", 4, 230),
                CreateMock("mock_5", "Chloe Bautista", 5, 175),
                CreateMock("mock_6", "Ethan Garcia", 4, 120),
                CreateMock("mock_7", "Ava Villanueva", 6, 75),
            };
        }

        static LeaderboardEntry CreateMock(string id, string name, int grade, int points)
        {
            int level = LevelForPoints(points);
            return new LeaderboardEntry
            {
                studentId = id,
                displayName = name,
                grade = grade,
                points = points,
                level = level,
                rankTitle = RankTitleForLevel(level),
                isCurrentUser = false
            };
        }

        static void MergeCurrentPlayer(List<LeaderboardEntry> entries)
        {
            var session = GameSession.Instance;
            if (session == null || !session.IsSignedIn) return;

            ProfileData me = ApiSession.IsFor(session.StudentId) ? ApiSession.Profile : null;
            int points = me != null ? me.total_points : session.Save.totalPoints;
            int level = (me != null && me.level > 0) ? me.level : session.GetStudentLevel();
            int grade = (me != null && me.grade > 0) ? me.grade : session.Grade;
            string name = (me != null && !string.IsNullOrEmpty(me.username))
                ? me.username
                : (string.IsNullOrEmpty(session.StudentId) ? "You" : session.StudentId);

            entries.Add(new LeaderboardEntry
            {
                studentId = session.StudentId,
                displayName = name + " (You)",
                grade = grade,
                points = points,
                level = level,
                rankTitle = RankTitleForLevel(level),
                isCurrentUser = true
            });
        }

        static int LevelForPoints(int pts)
        {
            if (pts >= 400) return 5;
            if (pts >= 250) return 4;
            if (pts >= 150) return 3;
            if (pts >= 75) return 2;
            return 1;
        }

        static string RankTitleForLevel(int level)
        {
            switch (level)
            {
                case 1: return "Apprentice Learner";
                case 2: return "Curious Explorer";
                case 3: return "Knowledge Seeker";
                case 4: return "Honor Scholar";
                case 5: return "Master Scholar";
                default: return "NutriMind Scholar";
            }
        }
    }
}
