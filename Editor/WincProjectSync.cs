using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace UnityWinc
{
    internal sealed class WincProjectSync
    {
        private readonly Lazy<IWincProjectGenerator> m_Generator;
        private readonly Action m_OnPostSync;
        private bool m_IsSyncing;
        private bool m_SyncedThisTick;

        internal WincProjectSync(Lazy<IWincProjectGenerator> generator, Action onPostSync = null)
        {
            m_Generator = generator;
            m_OnPostSync = onPostSync;
        }

        internal IWincProjectGenerator Generator => m_Generator.Value;

        internal bool EnsureSolutionGenerated()
        {
            if (m_SyncedThisTick || m_IsSyncing)
                return false;

            if (m_Generator.Value?.HasSolutionBeenGenerated() == false)
            {
                SyncAll();
                return true;
            }

            return false;
        }

        internal void SyncAll()
        {
            if (m_IsSyncing)
                return;

            m_IsSyncing = true;
            try
            {
                var generator = m_Generator.Value;
                if (generator != null)
                {
                    try
                    {
                        generator.Sync();
                        MarkSyncedThisTick();
                    }
                    catch (Exception exception)
                    {
                        Debug.LogError($"[Winc] Failed to regenerate project files: {exception.GetBaseException().Message}");
                    }
                }

                m_OnPostSync?.Invoke();
            }
            finally
            {
                m_IsSyncing = false;
            }
        }

        internal void SyncIfNeeded(string[] addedFiles, string[] deletedFiles, string[] movedFiles,
            string[] movedFromFiles, string[] importedFiles)
        {
            if (m_IsSyncing)
                return;

            var generator = m_Generator.Value;
            if (generator == null || !generator.HasSolutionBeenGenerated())
                return;

            var changedFiles = (addedFiles ?? Array.Empty<string>())
                .Union(deletedFiles ?? Array.Empty<string>())
                .Union(movedFiles ?? Array.Empty<string>())
                .Union(movedFromFiles ?? Array.Empty<string>());

            m_IsSyncing = true;
            try
            {
                generator.SyncIfNeeded(changedFiles, importedFiles ?? Array.Empty<string>());
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Winc] Failed to sync project files: {exception.GetBaseException().Message}");
            }
            finally
            {
                m_IsSyncing = false;
            }
        }

        private void MarkSyncedThisTick()
        {
            if (m_SyncedThisTick)
                return;

            m_SyncedThisTick = true;
            EditorApplication.delayCall += ClearSyncedThisTick;
        }

        private void ClearSyncedThisTick()
        {
            m_SyncedThisTick = false;
        }

        internal static IWincProjectGenerator CreateRiderGeneration()
        {
            var projectDirectory = Directory.GetParent(Application.dataPath)?.FullName;
            if (string.IsNullOrEmpty(projectDirectory))
            {
                Debug.LogWarning("[Winc] Cannot determine the Unity project directory for project generation.");
                return null;
            }

            var generator = RiderProjectGenerator.TryCreate(projectDirectory, out var error);
            if (generator == null)
                Debug.LogWarning($"[Winc] Rider project generation is unavailable: {error}");
            return generator;
        }
    }
}
