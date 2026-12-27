using System;
using System.Text.RegularExpressions;
using Unity.CodeEditor;
using UnityEditor;
using UnityEditor.Compilation;

namespace UnityWinc
{
    /// <summary>Aligns generated C# LangVersion with the active Unity compiler when Winc is selected.</summary>
    internal sealed class WincProjectFilePostprocessor : AssetPostprocessor
    {
        private static readonly Regex s_Latest = new Regex(@"(<LangVersion>\s*)latest(\s*</LangVersion>)", RegexOptions.IgnoreCase);

        public static string OnGeneratedCSProject(string path, string content)
        {
            // AssetPostprocessor callbacks are global; never alter project files for other editors.
            if (string.IsNullOrEmpty(content) || !(CodeEditor.CurrentEditor is WincExternalCodeEditor))
                return content;

            return s_Latest.Replace(content, match =>
                match.Groups[1].Value + GetLanguageVersion() + match.Groups[2].Value);
        }

        internal static string GetLanguageVersion()
        {
            try
            {
                foreach (var assembly in CompilationPipeline.GetAssemblies())
                {
                    var options = assembly.compilerOptions;
                    if (options == null || string.IsNullOrEmpty(options.LanguageVersion))
                        continue;
                    return options.LanguageVersion;
                }
            }
            catch (Exception)
            {
                // Fall back to the version table below when compiler options cannot be read.
            }

#if UNITY_2021_2_OR_NEWER
            return "9.0";
#elif UNITY_2020_2_OR_NEWER
            return "8.0";
#else
            return "7.3";
#endif
        }
    }
}
