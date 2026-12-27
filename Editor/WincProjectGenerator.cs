using System;
using System.Collections.Generic;
using System.Reflection;

namespace UnityWinc
{
    [Flags]
    internal enum WincProjectGenerationFlag
    {
        None = 0,
        Embedded = 1,
        Local = 2,
        Registry = 4,
        Git = 8,
        BuiltIn = 16,
        Unknown = 32,
        PlayerAssemblies = 64,
        LocalTarBall = 128
    }

    internal interface IWincProjectGenerator
    {
        string SolutionFile();
        bool HasSolutionBeenGenerated();
        void Sync();
        bool SyncIfNeeded(IEnumerable<string> affectedFiles, IEnumerable<string> reimportedFiles);
        bool HasFlag(WincProjectGenerationFlag flag);
        void ToggleFlag(WincProjectGenerationFlag flag);
    }

    /// <summary>
    /// Adapts the Rider Editor package's project generator (which only writes .sln and legacy .csproj)
    /// through reflection, so Rider and Winc share the same generated project files and preferences.
    /// </summary>
    internal sealed class RiderProjectGenerator : IWincProjectGenerator
    {
        private const string RiderAssemblyName = "Unity.Rider.Editor";
        private const string GeneratorTypeName = "Packages.Rider.Editor.ProjectGeneration.ProjectGeneration";
        private const string GeneratorInterfaceName = "Packages.Rider.Editor.ProjectGeneration.IGenerator";
        private const string ProviderInterfaceName = "Packages.Rider.Editor.ProjectGeneration.IAssemblyNameProvider";
        private const string ProviderFieldName = "m_AssemblyNameProvider";

        private readonly object m_Instance;
        private readonly MethodInfo m_SolutionFile;
        private readonly MethodInfo m_HasSolutionBeenGenerated;
        private readonly MethodInfo m_Sync;
        private readonly MethodInfo m_SyncIfNeeded;
        private readonly bool m_SyncIfNeededChecksProjectFiles;
        private readonly object m_Provider;
        private readonly PropertyInfo m_FlagProperty;
        private readonly MethodInfo m_ToggleFlag;
        private readonly Type m_FlagType;

        private RiderProjectGenerator(object instance, MethodInfo solutionFile, MethodInfo hasSolutionBeenGenerated,
            MethodInfo sync, MethodInfo syncIfNeeded, bool syncIfNeededChecksProjectFiles, object provider,
            PropertyInfo flagProperty, MethodInfo toggleFlag, Type flagType)
        {
            m_Instance = instance;
            m_SolutionFile = solutionFile;
            m_HasSolutionBeenGenerated = hasSolutionBeenGenerated;
            m_Sync = sync;
            m_SyncIfNeeded = syncIfNeeded;
            m_SyncIfNeededChecksProjectFiles = syncIfNeededChecksProjectFiles;
            m_Provider = provider;
            m_FlagProperty = flagProperty;
            m_ToggleFlag = toggleFlag;
            m_FlagType = flagType;
        }

        internal static RiderProjectGenerator TryCreate(string projectDirectory, out string error)
        {
            error = null;
            try
            {
                var generatorType = FindType(GeneratorTypeName);
                if (generatorType == null)
                {
                    error = "the Rider Editor package (com.unity.ide.rider) is not installed";
                    return null;
                }

                var instance = Activator.CreateInstance(generatorType,
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    binder: null, args: new object[] { projectDirectory }, culture: null);

                var syncIfNeeded = FindSyncIfNeeded(generatorType);
                if (syncIfNeeded == null)
                {
                    error = "SyncIfNeeded was not found on the Rider project generator";
                    return null;
                }

                var provider = ResolveProvider(instance, generatorType);
                if (provider == null)
                {
                    error = "the Rider project generator did not expose an assembly name provider";
                    return null;
                }

                var providerType = provider.GetType();
                var providerInterface = FindType(ProviderInterfaceName);
                var flagProperty = FindProperty(providerType, providerInterface, "ProjectGenerationFlag");
                var toggleFlag = FindMethod(providerType, "ToggleProjectGeneration", 1)
                    ?? FindMethod(providerInterface, "ToggleProjectGeneration", 1);
                if (flagProperty == null || toggleFlag == null)
                {
                    error = "package generation flags were not found on the Rider assembly name provider";
                    return null;
                }

                return new RiderProjectGenerator(
                    instance,
                    RequireMethod(generatorType, "SolutionFile"),
                    RequireMethod(generatorType, "HasSolutionBeenGenerated"),
                    RequireMethod(generatorType, "Sync"),
                    syncIfNeeded,
                    syncIfNeeded.GetParameters().Length > 2,
                    provider,
                    flagProperty,
                    toggleFlag,
                    flagProperty.PropertyType);
            }
            catch (Exception exception)
            {
                error = exception.GetBaseException().Message;
                return null;
            }
        }

        public string SolutionFile() => (string)m_SolutionFile.Invoke(m_Instance, null);

        public bool HasSolutionBeenGenerated() => (bool)m_HasSolutionBeenGenerated.Invoke(m_Instance, null);

        public void Sync() => m_Sync.Invoke(m_Instance, null);

        public bool SyncIfNeeded(IEnumerable<string> affectedFiles, IEnumerable<string> reimportedFiles)
        {
            var arguments = m_SyncIfNeededChecksProjectFiles
                ? new object[] { affectedFiles, reimportedFiles, false }
                : new object[] { affectedFiles, reimportedFiles };
            return (bool)m_SyncIfNeeded.Invoke(m_Instance, arguments);
        }

        public bool HasFlag(WincProjectGenerationFlag flag)
        {
            var current = Convert.ToInt32(m_FlagProperty.GetValue(m_Provider, null));
            return (current & (int)flag) == (int)flag;
        }

        public void ToggleFlag(WincProjectGenerationFlag flag)
            => m_ToggleFlag.Invoke(m_Provider, new[] { Enum.ToObject(m_FlagType, (int)flag) });

        private static object ResolveProvider(object instance, Type generatorType)
        {
            var generatorInterface = FindType(GeneratorInterfaceName);
            var property = generatorInterface?.GetProperty("AssemblyNameProvider",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (property != null)
                return property.GetValue(instance, null);

            var field = generatorType.GetField(ProviderFieldName,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return field?.GetValue(instance);
        }

        private static PropertyInfo FindProperty(Type type, Type fallbackInterface, string name)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            return type.GetProperty(name, flags) ?? fallbackInterface?.GetProperty(name, flags);
        }

        private static MethodInfo FindSyncIfNeeded(Type type)
        {
            // Rider 3.1 adds an optional checkProjectFiles parameter; older packages expose two parameters.
            foreach (var method in type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (method.Name != "SyncIfNeeded")
                    continue;
                var parameterCount = method.GetParameters().Length;
                if (parameterCount == 2 || parameterCount == 3)
                    return method;
            }

            return null;
        }

        private static MethodInfo FindMethod(Type type, string name, int parameterCount)
        {
            if (type == null)
                return null;

            foreach (var method in type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (method.Name == name && method.GetParameters().Length == parameterCount)
                    return method;
            }

            return null;
        }

        private static MethodInfo RequireMethod(Type type, string name)
        {
            var method = type.GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                binder: null, types: Type.EmptyTypes, modifiers: null);
            if (method == null)
                throw new MissingMethodException(type.FullName, name);
            return method;
        }

        private static Type FindType(string fullName)
        {
            var type = Type.GetType(fullName + ", " + RiderAssemblyName);
            if (type != null)
                return type;

            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                type = assembly.GetType(fullName, throwOnError: false);
                if (type != null)
                    return type;
            }

            return null;
        }
    }
}
