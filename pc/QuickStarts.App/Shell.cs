using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace QuickStarts.App;

[StructLayout(LayoutKind.Sequential)]
public struct SIZE { public int cx, cy; }

[GeneratedComInterface, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe")]
public partial interface IShellItem
{
    [PreserveSig] int BindToHandler(nint pbc, in Guid bhid, in Guid riid, out nint ppv);
    [PreserveSig] int GetParent(out nint parent);
    [PreserveSig] int GetDisplayName(uint sigdn, out nint name);
}

// IShellItem2 up to GetString. The unused methods only hold their places in the vtable.
[GeneratedComInterface, Guid("7e9fb0d3-919f-4307-ab2e-9b1860310c93")]
public partial interface IShellItem2
{
    [PreserveSig] int BindToHandler();
    [PreserveSig] int GetParent();
    [PreserveSig] int GetDisplayName();
    [PreserveSig] int GetAttributes();
    [PreserveSig] int Compare();
    [PreserveSig] int GetPropertyStore();
    [PreserveSig] int GetPropertyStoreWithCreateObject();
    [PreserveSig] int GetPropertyStoreForKeys();
    [PreserveSig] int GetPropertyDescriptionList();
    [PreserveSig] int Update();
    [PreserveSig] int GetProperty();
    [PreserveSig] int GetCLSID();
    [PreserveSig] int GetFileTime();
    [PreserveSig] int GetInt32();
    [PreserveSig] int GetString(in PropertyKey key, out nint value);
}

[StructLayout(LayoutKind.Sequential)]
public struct PropertyKey { public Guid Format; public uint Id; }

[GeneratedComInterface, Guid("70629033-e363-4a28-a567-0db78006e6d7")]
public partial interface IEnumShellItems
{
    [PreserveSig] int Next(uint celt, out nint item, out uint fetched);
}

[GeneratedComInterface, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b")]
public partial interface IShellItemImageFactory
{
    [PreserveSig] int GetImage(SIZE size, uint flags, out nint hbitmap);
}

public sealed record AppEntry(string Name, string Id, IShellItem Item);

/// <summary>Lists the Windows Applications folder (desktop and Store apps) without reflection-based COM.</summary>
public static partial class Shell
{
    private static readonly Guid AppsFolder = new("1e87508d-89c2-42f0-8a7e-645a0f50ca58");
    private static readonly Guid BhidEnumItems = new("94f60519-2850-4924-aa5a-d15e84868039");
    private static readonly StrategyBasedComWrappers Com = new();

    private const uint NormalDisplay = 0;
    private const uint ParentRelativeParsing = 0x80018001;

    [LibraryImport("shell32.dll")]
    private static partial int SHGetKnownFolderItem(in Guid rfid, uint flags, nint token, in Guid riid, out nint ppv);

    private static readonly PropertyKey LinkTarget = new() { Format = new Guid("b9b4b3fc-2b51-4a42-b5d8-324146afcf25"), Id = 2 };

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SHCreateItemFromParsingName(string path, nint bindContext, in Guid riid, out nint ppv);

    /// <summary>The program or address a shortcut points to; empty for Store apps.</summary>
    public static string Target(IShellItem item)
    {
        if (item is not IShellItem2 full || full.GetString(LinkTarget, out var p) != 0) return "";
        try { return Marshal.PtrToStringUni(p) ?? ""; }
        finally { Marshal.FreeCoTaskMem(p); }
    }

    public static IShellItem? Item(string path) =>
        SHCreateItemFromParsingName(path, 0, typeof(IShellItem).GUID, out var p) == 0 ? Wrap<IShellItem>(p) : null;

    private static T Wrap<T>(nint p)
    {
        try { return (T)Com.GetOrCreateObjectForComInstance(p, CreateObjectFlags.None); }
        finally { Marshal.Release(p); }
    }

    private static string Name(IShellItem item, uint kind)
    {
        if (item.GetDisplayName(kind, out var p) != 0) return "";
        try { return Marshal.PtrToStringUni(p) ?? ""; }
        finally { Marshal.FreeCoTaskMem(p); }
    }

    public static List<AppEntry> Apps()
    {
        Marshal.ThrowExceptionForHR(SHGetKnownFolderItem(AppsFolder, 0, 0, typeof(IShellItem).GUID, out var pFolder));
        var folder = Wrap<IShellItem>(pFolder);
        Marshal.ThrowExceptionForHR(folder.BindToHandler(0, BhidEnumItems, typeof(IEnumShellItems).GUID, out var pEnum));
        var items = Wrap<IEnumShellItems>(pEnum);

        var result = new List<AppEntry>();
        while (items.Next(1, out var pItem, out var fetched) == 0 && fetched == 1)
        {
            var item = Wrap<IShellItem>(pItem);
            result.Add(new AppEntry(Name(item, NormalDisplay), Name(item, ParentRelativeParsing), item));
        }
        return result;
    }
}
