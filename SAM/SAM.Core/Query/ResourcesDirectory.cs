// SPDX-License-Identifier: LGPL-3.0-or-later
// Copyright (c) 2020–2026 Michal Dengusiak & Jakub Ziolkowski and contributors

using System.Collections.Generic;
using System.Reflection;

namespace SAM.Core
{
    public static partial class Query
    {
        /// <summary>
        /// The resources folder. Use <see cref="ResourcesPath(Assembly, string)"/> to find one file in it: the user's
        /// folder in Documents\SAM may hold some files and not others.
        /// </summary>
        public static string ResourcesDirectory(this Setting setting)
        {
            List<string> rootDirectories = ResourcesRootDirectories(setting);
            if (rootDirectories == null)
                return null;

            return ResourcesDirectory(rootDirectories, string.Empty);
        }

        public static string ResourcesDirectory()
        {
            return ResourcesDirectory(ActiveSetting.Setting);
        }

        public static string ResourcesDirectory(this Setting setting, Assembly assembly)
        {
            string relativeDirectory = AssemblyDirectoryName(assembly);
            if (string.IsNullOrWhiteSpace(relativeDirectory))
                return null;

            List<string> rootDirectories = ResourcesRootDirectories(setting);
            if (rootDirectories == null)
                return null;

            return ResourcesDirectory(rootDirectories, relativeDirectory);
        }

        public static string ResourcesDirectory(Assembly assembly)
        {
            return ResourcesDirectory(ActiveSetting.Setting, assembly);
        }
    }
}
