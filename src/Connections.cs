using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Windows.Devices.Radios;
using Windows.Foundation;

namespace Chengyu
{
    // Real inline system controls: Wi-Fi networks/connect/disconnect/radio toggle,
    // Bluetooth paired/connected devices & radio toggle, WMI screen brightness, CoreAudio volume & outputs.
    internal static class Connections
    {
        static readonly Regex VirtualAdapter = new Regex(
            @"virtual|hyper-v|vethernet|vmware|vpn|wireguard|tailscale|zerotier|wintun|tap-windows|loopback|wi-fi direct|虚拟",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static Task<T> AwaitOp<T>(IAsyncOperation<T> op)
        {
            var tcs = new TaskCompletionSource<T>();
            if (op == null) { tcs.TrySetResult(default(T)); return tcs.Task; }
            op.Completed = delegate(IAsyncOperation<T> info, AsyncStatus status) {
                try
                {
                    if (status == AsyncStatus.Completed) tcs.TrySetResult(info.GetResults());
                    else if (status == AsyncStatus.Canceled) tcs.TrySetCanceled();
                    else tcs.TrySetException(info.ErrorCode ?? new Exception("WinRT radio error."));
                }
                catch (Exception ex) { tcs.TrySetException(ex); }
            };
            return tcs.Task;
        }

        public static object Read()
        {
            bool online = false, wireless = false, charging = false, muted = false;
            int speed = -1, volume = -1, best = -1;
            string adapter = "未连接";
            try
            {
                foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    var type = nic.NetworkInterfaceType;
                    if (nic.OperationalStatus != OperationalStatus.Up ||
                        type == NetworkInterfaceType.Loopback || type == NetworkInterfaceType.Tunnel) continue;
                    try
                    {
                        var properties = nic.GetIPProperties();
                        bool usable = false;
                        foreach (var unicast in properties.UnicastAddresses)
                        {
                            IPAddress address = unicast.Address;
                            if (IPAddress.IsLoopback(address) || address.IsIPv6LinkLocal) continue;
                            var bytes = address.GetAddressBytes();
                            if (bytes.Length == 4 && bytes[0] == 169 && bytes[1] == 254) continue;
                            usable = true;
                            break;
                        }
                        if (!usable) continue;
                        bool wifi = type == NetworkInterfaceType.Wireless80211;
                        bool cellular = type == NetworkInterfaceType.Wwanpp || type == NetworkInterfaceType.Wwanpp2;
                        bool software = VirtualAdapter.IsMatch(nic.Description) || type == NetworkInterfaceType.Ppp;
                        bool gateway = properties.GatewayAddresses.Count != 0;
                        if (software && !gateway) continue;
                        long bits = nic.Speed;
                        int mbps = bits < 1 ? -1 : (int)Math.Min(int.MaxValue, Math.Max(1, bits / 1000000L));
                        int rank = (software ? 0 : 2) + (gateway ? 1 : 0);
                        if (rank < best || (rank == best && mbps <= speed)) continue;
                        best = rank;
                        online = true;
                        wireless = wifi;
                        speed = mbps;
                        adapter = software ? "虚拟网络" : wifi ? "Wi-Fi" : cellular ? "移动网络" : "以太网";
                    }
                    catch (NetworkInformationException) { }
                }
            }
            catch (Exception) { }

            string ssid = "";
            if (wireless)
            {
                try { ssid = GetConnectedSsid(); } catch { }
                if (!String.IsNullOrEmpty(ssid)) adapter = ssid;
            }

            try { charging = SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Online; }
            catch (Exception) { }
            try { ReadAudio(out volume, out muted); }
            catch (Exception) { volume = -1; muted = false; }

            int brightness = ReadBrightness();
            string btSummary = "";
            int btConnected = 0;
            try
            {
                var btDevs = EnumBluetoothDevices();
                foreach (var d in btDevs)
                {
                    if (d.Connected)
                    {
                        btConnected++;
                        if (btSummary.Length == 0) btSummary = d.Name;
                    }
                }
            }
            catch { }

            return new
            {
                online, wireless, adapter, ssid, speed, charging, volume, muted,
                brightness, btConnected, btPrimary = btSummary
            };
        }

        // ==================== SCREEN BRIGHTNESS (WMI) ====================
        public static int ReadBrightness()
        {
            try
            {
                using (var searcher = new ManagementObjectSearcher("root\\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness"))
                using (var results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                        return Convert.ToInt32(obj["CurrentBrightness"]);
                }
            }
            catch { }
            return -1;
        }

        public static int SetBrightness(int percent)
        {
            int level = Math.Max(0, Math.Min(100, percent));
            try
            {
                using (var searcher = new ManagementObjectSearcher("root\\WMI", "SELECT * FROM WmiMonitorBrightnessMethods"))
                using (var results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        obj.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)level });
                        return level;
                    }
                }
            }
            catch { }
            return -1;
        }

        // ==================== WINRT RADIO ON/OFF (WI-FI & BLUETOOTH) ====================
        static async Task<bool?> GetRadioStateAsync(RadioKind kind)
        {
            try
            {
                var radios = await AwaitOp(Radio.GetRadiosAsync());
                if (radios == null) return null;
                foreach (var r in radios)
                {
                    if (r.Kind == kind) return r.State == RadioState.On;
                }
            }
            catch { }
            return null;
        }

        public static async Task<bool> ToggleRadioAsync(string kindName, bool on)
        {
            try
            {
                RadioKind kind = kindName == "wifi" ? RadioKind.WiFi : RadioKind.Bluetooth;
                await AwaitOp(Radio.RequestAccessAsync());
                var radios = await AwaitOp(Radio.GetRadiosAsync());
                if (radios == null) return false;
                bool changed = false;
                foreach (var r in radios)
                {
                    if (r.Kind == kind)
                    {
                        await AwaitOp(r.SetStateAsync(on ? RadioState.On : RadioState.Off));
                        changed = true;
                    }
                }
                return changed;
            }
            catch { return false; }
        }

        // ==================== NATIVE WLANAPI (WI-FI LIST / CONNECT / DISCONNECT) ====================
        [DllImport("wlanapi.dll")]
        static extern uint WlanOpenHandle(uint clientVersion, IntPtr reserved, out uint negotiatedVersion, out IntPtr clientHandle);

        [DllImport("wlanapi.dll")]
        static extern uint WlanCloseHandle(IntPtr clientHandle, IntPtr reserved);

        [DllImport("wlanapi.dll")]
        static extern void WlanFreeMemory(IntPtr memory);

        [DllImport("wlanapi.dll")]
        static extern uint WlanEnumInterfaces(IntPtr clientHandle, IntPtr reserved, out IntPtr interfaceList);

        [DllImport("wlanapi.dll")]
        static extern uint WlanGetAvailableNetworkList(IntPtr clientHandle, ref Guid interfaceGuid, uint flags, IntPtr reserved, out IntPtr networkList);

        [DllImport("wlanapi.dll")]
        static extern uint WlanDisconnect(IntPtr clientHandle, ref Guid interfaceGuid, IntPtr reserved);

        [DllImport("wlanapi.dll", CharSet = CharSet.Unicode)]
        static extern uint WlanConnect(IntPtr clientHandle, ref Guid interfaceGuid, ref WLAN_CONNECTION_PARAMETERS parameters, IntPtr reserved);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct WLAN_INTERFACE_INFO
        {
            public Guid InterfaceGuid;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string strInterfaceDescription;
            public int isState;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct DOT11_SSID
        {
            public uint uSSIDLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
            public byte[] ucSSID;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct WLAN_AVAILABLE_NETWORK
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string strProfileName;
            public DOT11_SSID dot11Ssid;
            public int dot11BssType;
            public uint uNumberOfBssids;
            public bool bNetworkConnectable;
            public uint wlanNotConnectableReason;
            public uint uNumberOfPhyTypes;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)]
            public int[] dot11PhyTypes;
            public bool bMorePhyTypes;
            public uint wlanSignalQuality;
            public bool bSecurityEnabled;
            public int dot11DefaultAuthAlgorithm;
            public int dot11DefaultCipherAlgorithm;
            public uint dwFlags;
            public uint dwReserved;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct WLAN_CONNECTION_PARAMETERS
        {
            public int wlanConnectionMode; // 0 = wlan_connection_mode_profile
            public string strProfile;
            public IntPtr pDot11Ssid;
            public IntPtr pDesiredBssidList;
            public int dot11BssType; // 1 = infrastructure
            public uint dwFlags;
        }

        static bool TryFirstWifiGuid(out IntPtr handle, out Guid guid)
        {
            handle = IntPtr.Zero;
            guid = Guid.Empty;
            uint ver;
            if (WlanOpenHandle(2, IntPtr.Zero, out ver, out handle) != 0) return false;
            IntPtr listPtr;
            if (WlanEnumInterfaces(handle, IntPtr.Zero, out listPtr) != 0 || listPtr == IntPtr.Zero)
            {
                WlanCloseHandle(handle, IntPtr.Zero);
                handle = IntPtr.Zero;
                return false;
            }
            try
            {
                int count = Marshal.ReadInt32(listPtr, 0);
                if (count <= 0)
                {
                    WlanCloseHandle(handle, IntPtr.Zero);
                    handle = IntPtr.Zero;
                    return false;
                }
                IntPtr itemPtr = new IntPtr(listPtr.ToInt64() + 8);
                var info = (WLAN_INTERFACE_INFO)Marshal.PtrToStructure(itemPtr, typeof(WLAN_INTERFACE_INFO));
                guid = info.InterfaceGuid;
                return true;
            }
            finally { WlanFreeMemory(listPtr); }
        }

        static string GetConnectedSsid()
        {
            IntPtr h; Guid g;
            if (!TryFirstWifiGuid(out h, out g)) return "";
            try
            {
                IntPtr netListPtr;
                if (WlanGetAvailableNetworkList(h, ref g, 0, IntPtr.Zero, out netListPtr) != 0 || netListPtr == IntPtr.Zero)
                    return "";
                try
                {
                    int count = Marshal.ReadInt32(netListPtr, 0);
                    int size = Marshal.SizeOf(typeof(WLAN_AVAILABLE_NETWORK));
                    long baseAddr = netListPtr.ToInt64() + 8;
                    for (int i = 0; i < count; i++)
                    {
                        var net = (WLAN_AVAILABLE_NETWORK)Marshal.PtrToStructure(new IntPtr(baseAddr + i * size), typeof(WLAN_AVAILABLE_NETWORK));
                        if ((net.dwFlags & 1) != 0) // WLAN_AVAILABLE_NETWORK_CONNECTED
                        {
                            int len = (int)Math.Min(32, net.dot11Ssid.uSSIDLength);
                            if (len > 0) return Encoding.UTF8.GetString(net.dot11Ssid.ucSSID, 0, len);
                        }
                    }
                }
                finally { WlanFreeMemory(netListPtr); }
            }
            finally { WlanCloseHandle(h, IntPtr.Zero); }
            return "";
        }

        public static async Task<object> GetWifiDetailsAsync()
        {
            bool? radio = await GetRadioStateAsync(RadioKind.WiFi);
            var networks = new List<object>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string connectedSsid = "";

            IntPtr h; Guid g;
            if (TryFirstWifiGuid(out h, out g))
            {
                try
                {
                    IntPtr netListPtr;
                    if (WlanGetAvailableNetworkList(h, ref g, 0, IntPtr.Zero, out netListPtr) == 0 && netListPtr != IntPtr.Zero)
                    {
                        try
                        {
                            int count = Marshal.ReadInt32(netListPtr, 0);
                            int size = Marshal.SizeOf(typeof(WLAN_AVAILABLE_NETWORK));
                            long baseAddr = netListPtr.ToInt64() + 8;
                            var raw = new List<WLAN_AVAILABLE_NETWORK>();
                            for (int i = 0; i < count; i++)
                                raw.Add((WLAN_AVAILABLE_NETWORK)Marshal.PtrToStructure(new IntPtr(baseAddr + i * size), typeof(WLAN_AVAILABLE_NETWORK)));

                            raw.Sort(delegate(WLAN_AVAILABLE_NETWORK a, WLAN_AVAILABLE_NETWORK b) {
                                int ca = (a.dwFlags & 1) != 0 ? 1 : 0;
                                int cb = (b.dwFlags & 1) != 0 ? 1 : 0;
                                if (ca != cb) return cb.CompareTo(ca);
                                int pa = !String.IsNullOrEmpty(a.strProfileName) ? 1 : 0;
                                int pb = !String.IsNullOrEmpty(b.strProfileName) ? 1 : 0;
                                if (pa != pb) return pb.CompareTo(pa);
                                return b.wlanSignalQuality.CompareTo(a.wlanSignalQuality);
                            });

                            foreach (var net in raw)
                            {
                                int len = (int)Math.Min(32, net.dot11Ssid.uSSIDLength);
                                if (len <= 0) continue;
                                string ssid = Encoding.UTF8.GetString(net.dot11Ssid.ucSSID, 0, len).Trim();
                                if (ssid.Length == 0 || !seen.Add(ssid)) continue;
                                bool conn = (net.dwFlags & 1) != 0;
                                if (conn) connectedSsid = ssid;
                                networks.Add(new
                                {
                                    ssid,
                                    profile = net.strProfileName ?? "",
                                    hasProfile = !String.IsNullOrEmpty(net.strProfileName),
                                    connected = conn,
                                    signal = (int)net.wlanSignalQuality,
                                    secured = net.bSecurityEnabled
                                });
                                if (networks.Count >= 14) break;
                            }
                        }
                        finally { WlanFreeMemory(netListPtr); }
                    }
                }
                finally { WlanCloseHandle(h, IntPtr.Zero); }
            }

            return new { enabled = radio ?? (networks.Count > 0), canToggle = radio.HasValue, connectedSsid, networks = networks.ToArray() };
        }

        public static bool ConnectWifi(string profileName)
        {
            if (String.IsNullOrEmpty(profileName)) return false;
            IntPtr h; Guid g;
            if (!TryFirstWifiGuid(out h, out g)) return false;
            try
            {
                var p = new WLAN_CONNECTION_PARAMETERS
                {
                    wlanConnectionMode = 0,
                    strProfile = profileName,
                    pDot11Ssid = IntPtr.Zero,
                    pDesiredBssidList = IntPtr.Zero,
                    dot11BssType = 1,
                    dwFlags = 0
                };
                return WlanConnect(h, ref g, ref p, IntPtr.Zero) == 0;
            }
            finally { WlanCloseHandle(h, IntPtr.Zero); }
        }

        public static bool DisconnectWifi()
        {
            IntPtr h; Guid g;
            if (!TryFirstWifiGuid(out h, out g)) return false;
            try { return WlanDisconnect(h, ref g, IntPtr.Zero) == 0; }
            finally { WlanCloseHandle(h, IntPtr.Zero); }
        }

        // ==================== BLUETOOTH DEVICES (BluetoothApis.dll + WinRT Radio) ====================
        struct BtEntry { public string Name; public bool Connected; public bool Remembered; }

        [StructLayout(LayoutKind.Sequential)]
        struct SYSTEMTIME { public ushort Year, Month, DayOfWeek, Day, Hour, Minute, Second, Milliseconds; }

        [StructLayout(LayoutKind.Sequential)]
        struct BLUETOOTH_DEVICE_SEARCH_PARAMS
        {
            public uint dwSize;
            [MarshalAs(UnmanagedType.Bool)] public bool fReturnAuthenticated;
            [MarshalAs(UnmanagedType.Bool)] public bool fReturnRemembered;
            [MarshalAs(UnmanagedType.Bool)] public bool fReturnUnknown;
            [MarshalAs(UnmanagedType.Bool)] public bool fReturnConnected;
            [MarshalAs(UnmanagedType.Bool)] public bool fIssueInquiry;
            public byte cTimeoutMultiplier;
            public IntPtr hRadio;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct BLUETOOTH_DEVICE_INFO
        {
            public uint dwSize;
            public ulong Address;
            public uint ulClassofDevice;
            [MarshalAs(UnmanagedType.Bool)] public bool fConnected;
            [MarshalAs(UnmanagedType.Bool)] public bool fRemembered;
            [MarshalAs(UnmanagedType.Bool)] public bool fAuthenticated;
            public SYSTEMTIME stLastSeen;
            public SYSTEMTIME stLastUsed;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 248)]
            public string szName;
        }

        [DllImport("BluetoothApis.dll", SetLastError = true)]
        static extern IntPtr BluetoothFindFirstDevice(ref BLUETOOTH_DEVICE_SEARCH_PARAMS pbtsp, ref BLUETOOTH_DEVICE_INFO pbtdi);

        [DllImport("BluetoothApis.dll", SetLastError = true)]
        static extern bool BluetoothFindNextDevice(IntPtr hFind, ref BLUETOOTH_DEVICE_INFO pbtdi);

        [DllImport("BluetoothApis.dll", SetLastError = true)]
        static extern bool BluetoothFindDeviceClose(IntPtr hFind);

        static List<BtEntry> EnumBluetoothDevices()
        {
            var list = new List<BtEntry>();
            var sp = new BLUETOOTH_DEVICE_SEARCH_PARAMS
            {
                dwSize = (uint)Marshal.SizeOf(typeof(BLUETOOTH_DEVICE_SEARCH_PARAMS)),
                fReturnAuthenticated = true,
                fReturnRemembered = true,
                fReturnConnected = true,
                fReturnUnknown = false,
                fIssueInquiry = false,
                cTimeoutMultiplier = 0,
                hRadio = IntPtr.Zero
            };
            var info = new BLUETOOTH_DEVICE_INFO { dwSize = (uint)Marshal.SizeOf(typeof(BLUETOOTH_DEVICE_INFO)) };
            IntPtr find = BluetoothFindFirstDevice(ref sp, ref info);
            if (find == IntPtr.Zero) return list;
            try
            {
                do
                {
                    string name = (info.szName ?? "").Trim();
                    if (name.Length > 0)
                        list.Add(new BtEntry { Name = name, Connected = info.fConnected, Remembered = info.fRemembered });
                } while (BluetoothFindNextDevice(find, ref info) && list.Count < 20);
            }
            finally { BluetoothFindDeviceClose(find); }
            list.Sort((a, b) => b.Connected.CompareTo(a.Connected));
            return list;
        }

        public static async Task<object> GetBluetoothDetailsAsync()
        {
            bool? radio = await GetRadioStateAsync(RadioKind.Bluetooth);
            var devices = new List<object>();
            try
            {
                foreach (var d in EnumBluetoothDevices())
                    devices.Add(new { name = d.Name, connected = d.Connected, paired = d.Remembered });
            }
            catch { }
            return new { enabled = radio ?? (devices.Count > 0), canToggle = radio.HasValue, devices = devices.ToArray() };
        }

        // ==================== AUDIO / ACTIONS ====================
        public static void Action(string name)
        {
            string uri;
            if (name.StartsWith("level:", StringComparison.Ordinal))
            {
                int percent, actual; bool muted;
                if (!int.TryParse(name.Substring(6), out percent) || percent < 0 || percent > 100)
                    throw new ArgumentException("音量范围为 0 至 100");
                ReadAudio(out actual, out muted, percent);
                return;
            }
            if (name.StartsWith("brightness:", StringComparison.Ordinal))
            {
                int b;
                if (int.TryParse(name.Substring(11), out b)) SetBrightness(b);
                return;
            }
            switch (name)
            {
                case "wifi": uri = "ms-settings:network-wifi"; break;
                case "bluetooth": uri = "ms-settings:bluetooth"; break;
                case "sound": uri = "ms-settings:sound"; break;
                case "display": uri = "ms-settings:display"; break;
                case "battery": uri = "ms-settings:batterysaver"; break;
                case "mute": VolumeKey(Keys.VolumeMute); return;
                case "down": VolumeKey(Keys.VolumeDown); return;
                case "up": VolumeKey(Keys.VolumeUp); return;
                default: throw new ArgumentException("不支持的系统操作");
            }
            using (Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true })) { }
        }

        [DllImport("user32.dll")]
        static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);

        static void VolumeKey(Keys key)
        {
            const uint Extended = 1, KeyUp = 2;
            keybd_event((byte)key, 0, Extended, UIntPtr.Zero);
            keybd_event((byte)key, 0, Extended | KeyUp, UIntPtr.Zero);
        }

        static void ReadAudio(out int volume, out bool muted, int requested = -1)
        {
            var enumerator = (IMMDeviceEnumerator)new DeviceEnumerator();
            IMMDevice speaker = null;
            object endpoint = null;
            try
            {
                enumerator.GetDefaultAudioEndpoint(0, 1, out speaker);
                Guid iid = typeof(IAudioEndpointVolume).GUID;
                speaker.Activate(ref iid, 23, IntPtr.Zero, out endpoint);
                var control = (IAudioEndpointVolume)endpoint;
                if (requested >= 0) control.SetMasterVolumeLevelScalar(requested / 100f, IntPtr.Zero);
                float scalar;
                control.GetMasterVolumeLevelScalar(out scalar);
                control.GetMute(out muted);
                volume = (int)Math.Round(100.0 * Math.Min(1, Math.Max(0, scalar)));
            }
            finally
            {
                if (endpoint != null) Marshal.ReleaseComObject(endpoint);
                if (speaker != null) Marshal.ReleaseComObject(speaker);
                Marshal.ReleaseComObject(enumerator);
            }
        }

        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        class DeviceEnumerator { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator
        {
            void EnumAudioEndpoints();
            void GetDefaultAudioEndpoint(int flow, int role, out IMMDevice endpoint);
        }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice
        {
            void Activate(ref Guid iid, uint context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object endpoint);
        }
        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioEndpointVolume
        {
            void RegisterControlChangeNotify();
            void UnregisterControlChangeNotify();
            void GetChannelCount();
            void SetMasterVolumeLevel();
            void SetMasterVolumeLevelScalar(float scalar, IntPtr eventContext);
            void GetMasterVolumeLevel();
            void GetMasterVolumeLevelScalar(out float level);
            void SetChannelVolumeLevel();
            void SetChannelVolumeLevelScalar();
            void GetChannelVolumeLevel();
            void GetChannelVolumeLevelScalar();
            void SetMute();
            void GetMute([MarshalAs(UnmanagedType.Bool)] out bool muted);
        }
    }
}
