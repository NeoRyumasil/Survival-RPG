using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Survival.Story
{
    public enum PortraitSpeakerSide
    {
        Left = 0,
        Right = 1,
        Both = 2,
        None = 3
    }

    [Serializable]
    public struct DialogueLine
    {
        [Tooltip("Display name of the character speaking this line (leave empty for narration).")]
        public string speakerName;

        [Tooltip("Optional character portrait displayed on the left side.")]
        public Sprite leftPortrait;

        [Tooltip("Optional character portrait displayed on the right side.")]
        public Sprite rightPortrait;

        [Tooltip("Which portrait side is highlighted as the active speaker (default: Left).")]
        public PortraitSpeakerSide activeSide;

        [Tooltip("Dialogue text displayed in the dialogue box.")]
        [TextArea(2, 5)]
        public string content;
    }

    [CreateAssetMenu(fileName = "DialogueData", menuName = "Game/Story/Dialogue Data")]
    public class DialogueData : ScriptableObject
    {
        [Header("Story Identity")]
        [Tooltip("Unique story ID tracked across scene transitions (e.g., intro_day1, enter_void, pre_boss).")]
        public string storyId;

        [Header("Dialogue Sequence")]
        [Tooltip("Ordered sequence of dialogue lines to play.")]
        public List<DialogueLine> lines = new List<DialogueLine>();

        public static DialogueData CreateRuntime(string storyId, List<DialogueLine> lines)
        {
            DialogueData data = CreateInstance<DialogueData>();
            data.storyId = storyId;
            data.lines = lines ?? new List<DialogueLine>();
            return data;
        }
    }
}
