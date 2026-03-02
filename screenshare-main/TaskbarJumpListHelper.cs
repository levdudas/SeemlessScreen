using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace SeamlessSwitcher
{
    internal static class TaskbarJumpListHelper
    {
        internal const string ShowSwitcherArgument = "--show-switcher";
        internal const string SettingsArgument = "--settings";
        internal const string ActiveWindowModeArgument = "--active-window-mode";
        internal const string StopSharingArgument = "--stop-sharing";

        private const string AppUserModelId = "SeamlessSwitcher.App";
        private static readonly PropertyKey PKEY_Title = new(new Guid("F29F85E0-4FF9-1068-AB91-08002B27B3D9"), 2);
        private static bool _isInitialized;

        internal static void Initialize()
        {
            if (_isInitialized)
            {
                return;
            }

            int result = SetCurrentProcessExplicitAppUserModelID(AppUserModelId);
            if (result >= 0)
            {
                _isInitialized = true;
            }
        }

        internal static void UpdateTasks(string showSwitcherMenuText, bool isActiveWindowModeEnabled)
        {
            Initialize();

            try
            {
                var destinationList = (ICustomDestinationList)new CDestinationList();
                destinationList.SetAppID(AppUserModelId);

                Guid objectArrayGuid = typeof(IObjectArray).GUID;
                destinationList.BeginList(out _, ref objectArrayGuid, out _);

                var tasks = (IObjectCollection)new CEnumerableObjectCollection();
                tasks.AddObject(CreateTaskLink(showSwitcherMenuText, ShowSwitcherArgument));
                tasks.AddObject(CreateTaskLink(GetActiveWindowModeTaskText(isActiveWindowModeEnabled), ActiveWindowModeArgument));
                tasks.AddObject(CreateTaskLink("Stop sharing", StopSharingArgument));
                tasks.AddObject(CreateTaskLink("Settings", SettingsArgument));

                destinationList.AddUserTasks((IObjectArray)tasks);
                destinationList.CommitList();
            }
            catch
            {
                // Ignore if the shell does not support jump-list updates in this runtime context.
            }
        }

        private static IShellLinkW CreateTaskLink(string title, string arguments)
        {
            string executablePath = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName ?? string.Empty;
            if (string.IsNullOrWhiteSpace(executablePath))
            {
                throw new InvalidOperationException("Unable to resolve executable path for jump-list task.");
            }

            var shellLink = (IShellLinkW)new CShellLink();
            shellLink.SetPath(executablePath);
            shellLink.SetArguments(arguments);
            shellLink.SetIconLocation(executablePath, 0);

            var propertyStore = (IPropertyStore)shellLink;
            var titleVariant = new PropVariant(title);
            var titleKey = PKEY_Title;
            try
            {
                propertyStore.SetValue(ref titleKey, ref titleVariant);
                propertyStore.Commit();
            }
            finally
            {
                titleVariant.Dispose();
            }

            return shellLink;
        }

        private static string GetActiveWindowModeTaskText(bool isActiveWindowModeEnabled)
        {
            return isActiveWindowModeEnabled
                ? "[x] Follow Active Window"
                : "[ ] Follow Active Window";
        }

        internal static bool IsTaskCommand(string? argument)
        {
            return ExtractTaskCommand(argument) != null;
        }

        internal static string? ExtractTaskCommand(string? argument)
        {
            if (string.IsNullOrWhiteSpace(argument))
            {
                return null;
            }

            string normalized = NormalizeArgument(argument);
            if (string.Equals(normalized, ShowSwitcherArgument, StringComparison.OrdinalIgnoreCase))
            {
                return ShowSwitcherArgument;
            }

            if (string.Equals(normalized, SettingsArgument, StringComparison.OrdinalIgnoreCase))
            {
                return SettingsArgument;
            }

            if (string.Equals(normalized, ActiveWindowModeArgument, StringComparison.OrdinalIgnoreCase))
            {
                return ActiveWindowModeArgument;
            }

            if (string.Equals(normalized, StopSharingArgument, StringComparison.OrdinalIgnoreCase))
            {
                return StopSharingArgument;
            }

            if (normalized.Contains(ShowSwitcherArgument, StringComparison.OrdinalIgnoreCase))
            {
                return ShowSwitcherArgument;
            }

            if (normalized.Contains(SettingsArgument, StringComparison.OrdinalIgnoreCase))
            {
                return SettingsArgument;
            }

            if (normalized.Contains(ActiveWindowModeArgument, StringComparison.OrdinalIgnoreCase))
            {
                return ActiveWindowModeArgument;
            }

            if (normalized.Contains(StopSharingArgument, StringComparison.OrdinalIgnoreCase))
            {
                return StopSharingArgument;
            }

            return null;
        }

        private static string NormalizeArgument(string argument)
        {
            return argument.Trim().Trim('\"', '\'');
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SetCurrentProcessExplicitAppUserModelID(string appID);

        [DllImport("ole32.dll")]
        private static extern int PropVariantClear(ref PropVariant pvar);

        [ComImport]
        [Guid("77F10CF0-3DB5-4966-B520-B7C54FD35ED6")]
        private class CDestinationList
        {
        }

        [ComImport]
        [Guid("2D3468C1-36A7-43B6-AC24-D3F02FD9607A")]
        private class CEnumerableObjectCollection
        {
        }

        [ComImport]
        [Guid("00021401-0000-0000-C000-000000000046")]
        private class CShellLink
        {
        }

        [ComImport]
        [Guid("6332DEBF-87B5-4670-90C0-5E57B408A49E")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface ICustomDestinationList
        {
            void SetAppID([MarshalAs(UnmanagedType.LPWStr)] string appID);
            void BeginList(out uint minSlots, ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out object removedItems);
            void AppendCategory([MarshalAs(UnmanagedType.LPWStr)] string category, IObjectArray items);
            void AppendKnownCategory(KnownDestinationCategory category);
            void AddUserTasks(IObjectArray tasks);
            void CommitList();
            void GetRemovedDestinations(ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out object removedItems);
            void DeleteList([MarshalAs(UnmanagedType.LPWStr)] string appID);
            void AbortList();
        }

        [ComImport]
        [Guid("92CA9DCD-5622-4BBA-A805-5E9F541BD8C9")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IObjectArray
        {
            void GetCount(out uint objectCount);
            void GetAt(uint index, ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out object @object);
        }

        [ComImport]
        [Guid("5632B1A4-E38A-400A-928A-D4CD63230295")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IObjectCollection : IObjectArray
        {
            new void GetCount(out uint objectCount);
            new void GetAt(uint index, ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out object @object);
            void AddObject([MarshalAs(UnmanagedType.Interface)] object @object);
            void AddFromArray(IObjectArray source);
            void RemoveObjectAt(uint index);
            void Clear();
        }

        [ComImport]
        [Guid("000214F9-0000-0000-C000-000000000046")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int maxPath, out WIN32_FIND_DATAW findData, uint flags);
            void GetIDList(out IntPtr itemIdList);
            void SetIDList(IntPtr itemIdList);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder name, int maxName);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string name);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder directory, int maxPath);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string directory);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder arguments, int maxPath);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string arguments);
            void GetHotkey(out short hotkey);
            void SetHotkey(short hotkey);
            void GetShowCmd(out int showCommand);
            void SetShowCmd(int showCommand);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder iconPath, int iconPathLength, out int iconIndex);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string iconPath, int iconIndex);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string relativePath, uint reserved);
            void Resolve(IntPtr handle, uint flags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string filePath);
        }

        [ComImport]
        [Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPropertyStore
        {
            void GetCount(out uint propertyCount);
            void GetAt(uint propertyIndex, out PropertyKey key);
            void GetValue(ref PropertyKey key, out PropVariant value);
            void SetValue(ref PropertyKey key, ref PropVariant value);
            void Commit();
        }

        private enum KnownDestinationCategory
        {
            Frequent = 1,
            Recent
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WIN32_FIND_DATAW
        {
            public uint FileAttributes;
            public System.Runtime.InteropServices.ComTypes.FILETIME CreationTime;
            public System.Runtime.InteropServices.ComTypes.FILETIME LastAccessTime;
            public System.Runtime.InteropServices.ComTypes.FILETIME LastWriteTime;
            public uint FileSizeHigh;
            public uint FileSizeLow;
            public uint Reserved0;
            public uint Reserved1;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string FileName;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)]
            public string AlternateFileName;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        private struct PropertyKey
        {
            public PropertyKey(Guid formatId, uint propertyId)
            {
                FormatId = formatId;
                PropertyId = propertyId;
            }

            public Guid FormatId;
            public uint PropertyId;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct PropVariant : IDisposable
        {
            [FieldOffset(0)]
            private ushort ValueType;

            [FieldOffset(8)]
            private IntPtr StringPointer;

            public PropVariant(string value)
            {
                StringPointer = Marshal.StringToCoTaskMemUni(value);
                ValueType = (ushort)VarEnum.VT_LPWSTR;
            }

            public void Dispose()
            {
                PropVariantClear(ref this);
            }
        }
    }
}
