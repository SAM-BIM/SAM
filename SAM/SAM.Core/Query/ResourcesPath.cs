// SPDX-License-Identifier: LGPL-3.0-or-later
// Copyright (c) 2020–2026 Michal Dengusiak & Jakub Ziolkowski and contributors

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace SAM.Core
{
    public static partial class Query
    {
        /// <summary>
        /// The path of a default resource file of an assembly, for example "SAM_ProfileLibrary.JSON" of
        /// SAM.Analytical. The user's own file in Documents\SAM wins; where it is missing, the file beside the loaded
        /// assemblies or the installed copy in %APPDATA%\SAM is used. Where the file is nowhere, the returned path
        /// does not exist. Nothing is created or copied.
        /// </summary>
        public static string ResourcesPath(this Setting setting, Assembly assembly, string relativePath)
        {
            string relativeDirectory = AssemblyDirectoryName(assembly);
            if (string.IsNullOrWhiteSpace(relativeDirectory) || string.IsNullOrWhiteSpace(relativePath))
                return null;

            List<string> rootDirectories = ResourcesRootDirectories(setting);
            if (rootDirectories == null)
                return null;

            return ResourcesPath(rootDirectories, relativeDirectory, relativePath);
        }

        public static string ResourcesPath(Assembly assembly, string relativePath)
        {
            return ResourcesPath(ActiveSetting.Setting, assembly, relativePath);
        }

        /// <summary>
        /// As <see cref="ResourcesPath(Assembly, string)"/>, for a file below the templates folder, for example
        /// "RDS\PDF_Print_RDS.xlsm".
        /// </summary>
        public static string TemplatesPath(Assembly assembly, string relativePath)
        {
            string templatesDirectoryName = ActiveSetting.Setting.GetValue<string>(CoreSettingParameter.TemplatesDirectoryName);
            if (string.IsNullOrWhiteSpace(templatesDirectoryName) || string.IsNullOrWhiteSpace(relativePath))
                return null;

            return ResourcesPath(ActiveSetting.Setting, assembly, System.IO.Path.Combine(templatesDirectoryName, relativePath));
        }

        /// <summary>
        /// The files of a resources folder of an assembly, one per file name, each taken from the same place
        /// <see cref="ResourcesPath(Assembly, string)"/> would take it from.
        /// </summary>
        public static List<string> ResourcesFilePaths(Assembly assembly, string relativeDirectory)
        {
            string assemblyDirectoryName = AssemblyDirectoryName(assembly);
            if (string.IsNullOrWhiteSpace(assemblyDirectoryName) || string.IsNullOrWhiteSpace(relativeDirectory))
                return null;

            List<string> rootDirectories = ResourcesRootDirectories(ActiveSetting.Setting);
            if (rootDirectories == null)
                return null;

            return ResourcesFilePaths(rootDirectories, System.IO.Path.Combine(assemblyDirectoryName, relativeDirectory));
        }

        /// <summary>The installed SAM folder of the current user, %APPDATA%\SAM, or null where there is none.</summary>
        public static string InstalledSAMDirectory()
        {
            string applicationData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

            return string.IsNullOrWhiteSpace(applicationData) ? null : System.IO.Path.Combine(applicationData, "SAM");
        }

        //"SAM.Analytical.Tas" keeps its resources in Analytical\Tas
        private static string AssemblyDirectoryName(Assembly assembly)
        {
            string name = assembly?.GetName().Name;
            if (string.IsNullOrWhiteSpace(name))
                return null;

            if (name.StartsWith("SAM."))
                name = name.Substring(4);

            return name.Replace(".", @"\");
        }

        private static List<string> ResourcesRootDirectories(Setting setting)
        {
            string resourcesDirectoryName = setting?.GetValue<string>(CoreSettingParameter.ResourcesDirectoryName);
            if (string.IsNullOrWhiteSpace(resourcesDirectoryName))
                return null;

            return ResourcesRootDirectories(UserSAMDirectory(), ExecutingAssemblyDirectory(), InstalledSAMDirectory(), resourcesDirectoryName);
        }

        //Best first: Documents\SAM, the parent of the loaded assemblies' folder, that folder, then the installed copy in
        //%APPDATA%\SAM. The installed copy is last so that a resources folder beside the loaded assemblies keeps its
        //priority; it is what a Rhino package folder, which has none, falls back to.
        internal static List<string> ResourcesRootDirectories(string userSAMDirectory, string assemblyDirectory, string installedSAMDirectory, string resourcesDirectoryName)
        {
            string[] directories = new string[]
            {
                userSAMDirectory,
                string.IsNullOrEmpty(assemblyDirectory) ? null : System.IO.Path.GetDirectoryName(assemblyDirectory),
                assemblyDirectory,
                installedSAMDirectory,
            };

            return directories
                .Where(x => !string.IsNullOrEmpty(x))
                .Select(x => System.IO.Path.Combine(x, resourcesDirectoryName))
                .ToList();
        }

        //A folder holding no file at all, such as a left over skeleton in Documents\SAM, does not hide one that does
        internal static string ResourcesDirectory(List<string> rootDirectories, string relativeDirectory)
        {
            List<string> directories = rootDirectories.ConvertAll(x => System.IO.Path.Combine(x, relativeDirectory));

            return directories.Find(HasFile)
                ?? directories.Find(System.IO.Directory.Exists)
                ?? BesideAssemblyDirectory(directories);
        }

        internal static string ResourcesPath(List<string> rootDirectories, string relativeDirectory, string relativePath)
        {
            string result = rootDirectories
                .Select(x => System.IO.Path.Combine(x, relativeDirectory, relativePath))
                .FirstOrDefault(System.IO.File.Exists);

            return result ?? System.IO.Path.Combine(ResourcesDirectory(rootDirectories, relativeDirectory), relativePath);
        }

        internal static List<string> ResourcesFilePaths(List<string> rootDirectories, string relativeDirectory)
        {
            Dictionary<string, string> result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string rootDirectory in rootDirectories)
            {
                string directory = System.IO.Path.Combine(rootDirectory, relativeDirectory);
                if (!System.IO.Directory.Exists(directory))
                    continue;

                foreach (string path in System.IO.Directory.GetFiles(directory))
                {
                    string fileName = System.IO.Path.GetFileName(path);
                    if (!result.ContainsKey(fileName))
                        result[fileName] = path;
                }
            }

            return result.Values.ToList();
        }

        //The folder beside the loaded assemblies, third in the full list: what a missing resource has always resolved to
        private static string BesideAssemblyDirectory(List<string> directories)
        {
            return directories.Count > 2 ? directories[2] : directories.LastOrDefault();
        }

        private static bool HasFile(string directory)
        {
            if (!System.IO.Directory.Exists(directory))
                return false;

            try
            {
                return System.IO.Directory.EnumerateFiles(directory, "*", System.IO.SearchOption.AllDirectories).Any();
            }
            catch (Exception exception) when (exception is System.IO.IOException || exception is UnauthorizedAccessException)
            {
                //What cannot be looked into is left in place rather than skipped
                return true;
            }
        }
    }
}
