using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Showrunner.Player.Editor
{
    /// <summary>
    /// Tools > Audio > Build Game Audio: fills Resources/GameAudio from the Kenney Interface Sounds (CC0) in
    /// Assets/_Project/Audio/Kenney, matching clips by file name. Run again after adding sounds.
    /// </summary>
    public static class GameAudioBuilder
    {
        const string AssetPath = "Assets/_Project/Audio/Resources/GameAudio.asset";
        const string Folder = "Assets/_Project/Audio/Kenney";

        [MenuItem("Tools/Audio/Build Game Audio")]
        public static void Build()
        {
            var audio = AssetDatabase.LoadAssetAtPath<GameAudio>(AssetPath);
            if (audio == null)
            {
                audio = ScriptableObject.CreateInstance<GameAudio>();
                AssetDatabase.CreateAsset(audio, AssetPath);
            }

            audio.uiHover = Clips("tick_");
            audio.uiClick = Clips("click_");
            audio.uiToggle = Clips("switch_");
            audio.uiSelect = Clips("select_");

            audio.checkpoint = Clips("confirmation_");
            audio.finish = Clips("maximize_");
            audio.countdownTick = Clips("tick_");
            audio.countdownGo = Clips("confirmation_00");

            EditorUtility.SetDirty(audio);
            AssetDatabase.SaveAssets();
            Debug.Log("Game audio built: " + AssetPath);
        }

        static AudioClip[] Clips(string prefix)
        {
            var list = new List<AudioClip>();
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { Folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileName(path).StartsWith(prefix))
                    list.Add(AssetDatabase.LoadAssetAtPath<AudioClip>(path));
            }
            list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return list.ToArray();
        }
    }
}
