using System.Collections.Generic;
using UnityEngine;

namespace Game.Survival.Story
{
    public enum GuideQuestStage
    {
        NotStarted = 0,
        Quest1InProgress = 1,
        Quest2InProgress = 2,
        Completed = 3
    }

    public static class StoryProgressManager
    {
        private static readonly HashSet<string> _completedStoryIds = new HashSet<string>();

        public static GuideQuestStage CurrentGuideStage { get; set; } = GuideQuestStage.NotStarted;
        public static bool DefeatedLurkWeaver { get; set; }
        public static bool DefeatedNightWalker { get; set; }
        public static int GuidePostTutorialIndex { get; set; }
        public static int BridgeAttemptCount { get; set; } = 0;
        public static bool HasCrossedBridge { get; set; } = false;
        public static bool HasMetKeeper { get; set; } = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void InitializeOnLoad()
        {
            ResetProgress();
        }

        public static bool HasCompleted(string storyId)
        {
            if (string.IsNullOrWhiteSpace(storyId))
            {
                return false;
            }

            return _completedStoryIds.Contains(storyId);
        }

        public static void MarkCompleted(string storyId)
        {
            if (string.IsNullOrWhiteSpace(storyId))
            {
                return;
            }

            _completedStoryIds.Add(storyId);
        }

        public static void ResetProgress()
        {
            _completedStoryIds.Clear();
            CurrentGuideStage = GuideQuestStage.NotStarted;
            DefeatedLurkWeaver = false;
            DefeatedNightWalker = false;
            GuidePostTutorialIndex = 0;
            BridgeAttemptCount = 0;
            HasCrossedBridge = false;
            HasMetKeeper = false;
        }
    }
}
