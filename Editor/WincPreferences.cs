using System;
using UnityEditor;
using UnityEngine;

namespace UnityWinc
{
    internal sealed class WincPreferences
    {
        internal const string SyncConfigExclusionsKey = "unity_winc_sync_config_exclusions";

        private static readonly GUIContent s_SyncConfigLabel = new GUIContent(
            "Sync .winc/config.json exclusions",
            "Appends Unity-generated directories (such as Library/, Temp/, Logs/, Obj/, and *.meta) to project-level .winc/config.json files.exclude without overwriting existing entries.");

        private readonly IWincProjectGenerator m_Generator;
        private readonly Action m_SyncAll;
        private readonly Action m_SyncProjectConfig;
        private readonly string m_Version;

        internal static bool SyncConfigExclusions
        {
            get => EditorPrefs.GetBool(SyncConfigExclusionsKey, true);
            set => EditorPrefs.SetBool(SyncConfigExclusionsKey, value);
        }

        internal WincPreferences(IWincProjectGenerator generator, Action syncAll, Action syncProjectConfig = null)
        {
            m_Generator = generator;
            m_SyncAll = syncAll;
            m_SyncProjectConfig = syncProjectConfig;
            m_Version = UnityEditor.PackageManager.PackageInfo.FindForAssembly(GetType().Assembly)?.version;
        }

        internal void OnGUI()
        {
            if (!string.IsNullOrEmpty(m_Version))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.FlexibleSpace();
                    GUILayout.Label($"Winc {m_Version}");
                }
            }

            var syncExclusions = SyncConfigExclusions;
            var updatedSyncExclusions = EditorGUILayout.Toggle(s_SyncConfigLabel, syncExclusions);
            if (updatedSyncExclusions != syncExclusions)
            {
                SyncConfigExclusions = updatedSyncExclusions;
                if (updatedSyncExclusions)
                    m_SyncProjectConfig?.Invoke();
            }

            if (m_Generator == null)
            {
                EditorGUILayout.HelpBox(
                    "Project file generation requires the Rider Editor package (com.unity.ide.rider). File navigation is available.",
                    MessageType.Warning);
                return;
            }

            EditorGUILayout.LabelField("Generate .csproj files for:");
            using (new EditorGUI.IndentLevelScope())
            {
                DrawToggle(WincProjectGenerationFlag.Embedded, "Embedded packages");
                DrawToggle(WincProjectGenerationFlag.Local, "Local packages");
                DrawToggle(WincProjectGenerationFlag.Registry, "Registry packages");
                DrawToggle(WincProjectGenerationFlag.Git, "Git packages");
                DrawToggle(WincProjectGenerationFlag.BuiltIn, "Built-in packages");
                DrawToggle(WincProjectGenerationFlag.LocalTarBall, "Local tarball packages");
                DrawToggle(WincProjectGenerationFlag.Unknown, "Packages from unknown sources");
                DrawToggle(WincProjectGenerationFlag.PlayerAssemblies, "Player projects");

                if (GUI.Button(EditorGUI.IndentedRect(EditorGUILayout.GetControlRect()), "Regenerate project files"))
                    m_SyncAll();
            }
        }

        private void DrawToggle(WincProjectGenerationFlag flag, string label)
        {
            var enabled = m_Generator.HasFlag(flag);
            if (EditorGUILayout.Toggle(label, enabled) != enabled)
                m_Generator.ToggleFlag(flag);
        }
    }
}
