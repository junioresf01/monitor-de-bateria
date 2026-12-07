using System.Runtime.InteropServices;

namespace MonitorBateria.Devices.Headset;

/// <summary>Acesso mínimo ao Gerenciador de Configuração (CfgMgr32) para ler propriedades de dispositivos.</summary>
internal static class PnpDevices
{
    [StructLayout(LayoutKind.Sequential)]
    public struct DevPropKey(Guid fmtid, uint pid)
    {
        public Guid Fmtid = fmtid;
        public uint Pid = pid;
    }

    public static readonly DevPropKey FriendlyName = new(new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), 14);
    public static readonly DevPropKey BluetoothBattery = new(new Guid("104EA319-6EE2-4701-BD47-8DDBF425BBE5"), 2);

    private const int CR_SUCCESS = 0, CR_BUFFER_SMALL = 0x1A;
    private const uint CM_GETIDLIST_FILTER_ENUMERATOR = 0x1, CM_GETIDLIST_FILTER_PRESENT = 0x100;

    [DllImport("CfgMgr32.dll", CharSet = CharSet.Unicode)]
    private static extern int CM_Get_Device_ID_List_SizeW(out uint len, string? filter, uint flags);
    [DllImport("CfgMgr32.dll", CharSet = CharSet.Unicode)]
    private static extern int CM_Get_Device_ID_ListW(string? filter, char[] buffer, uint len, uint flags);
    [DllImport("CfgMgr32.dll", CharSet = CharSet.Unicode)]
    private static extern int CM_Locate_DevNodeW(out uint devInst, string id, uint flags);
    [DllImport("CfgMgr32.dll", CharSet = CharSet.Unicode)]
    private static extern int CM_Get_DevNode_PropertyW(uint devInst, ref DevPropKey key, out uint type, byte[]? buffer, ref uint size, uint flags);

    /// <summary>IDs de instância presentes sob um enumerador (ex.: "BTHENUM").</summary>
    public static IReadOnlyList<string> PresentIds(string enumerator)
    {
        const uint flags = CM_GETIDLIST_FILTER_ENUMERATOR | CM_GETIDLIST_FILTER_PRESENT;
        if (CM_Get_Device_ID_List_SizeW(out uint len, enumerator, flags) != CR_SUCCESS) return [];
        var buf = new char[len];
        if (CM_Get_Device_ID_ListW(enumerator, buf, len, flags) != CR_SUCCESS) return [];
        return new string(buf).Split('\0', StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>Valor bruto da propriedade (byte, string ou null).</summary>
    public static object? Property(string instanceId, DevPropKey key)
    {
        if (CM_Locate_DevNodeW(out uint dev, instanceId, 0) != CR_SUCCESS) return null;
        uint size = 0;
        int cr = CM_Get_DevNode_PropertyW(dev, ref key, out uint type, null, ref size, 0);
        if (cr != CR_BUFFER_SMALL || size == 0) return null;
        var buf = new byte[size];
        if (CM_Get_DevNode_PropertyW(dev, ref key, out type, buf, ref size, 0) != CR_SUCCESS) return null;
        return type switch
        {
            0x03 => buf[0],                                                   // DEVPROP_TYPE_BYTE
            0x12 => System.Text.Encoding.Unicode.GetString(buf).TrimEnd('\0'), // DEVPROP_TYPE_STRING
            _ => null,
        };
    }
}
