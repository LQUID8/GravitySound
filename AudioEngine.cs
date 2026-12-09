using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace GravitySound
{
    public class AppSessionInfo
    {
        public string GroupKey { get; set; }
        public int ProcessId { get; set; }
        public string DeviceId { get; set; }
        public string DisplayName { get; set; }
        public string WindowTitle { get; set; }
        public string ExePath { get; set; }
        public bool IsSystemSounds { get; set; }
        public bool IsActive { get; set; }
        public float Volume { get; set; }
        public bool IsMuted { get; set; }
        public float Peak { get; set; }
        public Image AppIcon { get; set; }
        public List<int> RelatedProcessIds { get; set; }

        public AppSessionInfo()
        {
            RelatedProcessIds = new List<int>();
        }
    }

    public class AudioDeviceInfo
    {
        public string Id { get; set; }
        public string FriendlyName { get; set; }
        public string ShortName { get; set; }
        public string Description { get; set; }
        public bool IsDefault { get; set; }
        public float Volume { get; set; }
        public bool IsMuted { get; set; }
        public float Peak { get; set; }
        public List<AppSessionInfo> Sessions { get; set; }

        public AudioDeviceInfo()
        {
            Sessions = new List<AppSessionInfo>();
        }
    }

    internal sealed class AudioPolicyRouter
    {
        private const string DEVINTERFACE_AUDIO_RENDER = "#{e6327cad-dcec-4949-ae8a-991e976a79d2}";
        private const string MMDEVAPI_TOKEN = @"\\?\SWD#MMDEVAPI#";
        private const string ACTIVATABLE_CLASS_ID = "Windows.Media.Internal.AudioPolicyConfig";

        private IAudioPolicyConfigFactory21H2 _factory21H2;
        private IAudioPolicyConfigFactoryDownlevel _factoryDownlevel;
        private bool _initialized;

        private bool EnsureInitialized()
        {
            if (_initialized)
            {
                return _factory21H2 != null || _factoryDownlevel != null;
            }

            _initialized = true;
            IntPtr classIdHString = IntPtr.Zero;
            try
            {
                int hr = NativeMethods.WindowsCreateString(ACTIVATABLE_CLASS_ID, (uint)ACTIVATABLE_CLASS_ID.Length, out classIdHString);
                if (hr != 0 || classIdHString == IntPtr.Zero)
                {
                    return false;
                }

                // Try Windows 10 21H2+ / Windows 11 interface first
                Guid iid21H2 = typeof(IAudioPolicyConfigFactory21H2).GUID;
                object obj = null;
                hr = NativeMethods.RoGetActivationFactory(classIdHString, ref iid21H2, out obj);
                if (hr == 0 && obj != null)
                {
                    _factory21H2 = obj as IAudioPolicyConfigFactory21H2;
                    if (_factory21H2 != null)
                    {
                        return true;
                    }
                }

                // Fallback to Windows 10 1803-21H1 interface
                Guid iidDownlevel = typeof(IAudioPolicyConfigFactoryDownlevel).GUID;
                obj = null;
                hr = NativeMethods.RoGetActivationFactory(classIdHString, ref iidDownlevel, out obj);
                if (hr == 0 && obj != null)
                {
                    _factoryDownlevel = obj as IAudioPolicyConfigFactoryDownlevel;
                    if (_factoryDownlevel != null)
                    {
                        return true;
                    }
                }
            }
            catch
            {
                // OS may not support per-app routing
            }
            finally
            {
                if (classIdHString != IntPtr.Zero)
                {
                    NativeMethods.WindowsDeleteString(classIdHString);
                }
            }

            return false;
        }

        public bool SetAppOutputDevice(int processId, string deviceId)
        {
            if (processId <= 0)
            {
                return false;
            }

            if (!EnsureInitialized())
            {
                return false;
            }

            IntPtr deviceHString = IntPtr.Zero;
            try
            {
                if (!string.IsNullOrEmpty(deviceId))
                {
                    string fullId = MMDEVAPI_TOKEN + deviceId + DEVINTERFACE_AUDIO_RENDER;
                    int hrStr = NativeMethods.WindowsCreateString(fullId, (uint)fullId.Length, out deviceHString);
                    if (hrStr != 0)
                    {
                        return false;
                    }
                }

                if (_factory21H2 != null)
                {
                    int hr1 = _factory21H2.SetPersistedDefaultAudioEndpoint((uint)processId, EDataFlow.eRender, ERole.eMultimedia, deviceHString);
                    int hr2 = _factory21H2.SetPersistedDefaultAudioEndpoint((uint)processId, EDataFlow.eRender, ERole.eConsole, deviceHString);
                    return hr1 == 0 || hr2 == 0;
                }

                if (_factoryDownlevel != null)
                {
                    int hr1 = _factoryDownlevel.SetPersistedDefaultAudioEndpoint((uint)processId, EDataFlow.eRender, ERole.eMultimedia, deviceHString);
                    int hr2 = _factoryDownlevel.SetPersistedDefaultAudioEndpoint((uint)processId, EDataFlow.eRender, ERole.eConsole, deviceHString);
                    return hr1 == 0 || hr2 == 0;
                }
            }
            catch
            {
                return false;
            }
            finally
            {
                if (deviceHString != IntPtr.Zero)
                {
                    NativeMethods.WindowsDeleteString(deviceHString);
                }
            }

            return false;
        }
    }

    public sealed class AudioEngine : IMMNotificationClient, IDisposable
    {
        private readonly object _sync = new object();
        private readonly AudioPolicyRouter _policyRouter = new AudioPolicyRouter();
        private readonly Dictionary<string, Image> _iconCache = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<int, string> _pidGroupKeyCache = new Dictionary<int, string>();

        private IMMDeviceEnumerator _enumerator;
        private IPolicyConfigWin7 _policyConfig;
        private bool _disposed;

        public bool UseLogarithmicVolume { get; set; }

        public event EventHandler AudioTopologyChanged;

        public AudioEngine()
        {
            try
            {
                _enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
                _enumerator.RegisterEndpointNotificationCallback(this);
            }
            catch
            {
                _enumerator = null;
            }

            try
            {
                _policyConfig = (IPolicyConfigWin7)new PolicyConfigClientComObject();
            }
            catch
            {
                _policyConfig = null;
            }
        }

        public static float RawToDisplay(float raw, bool logarithmic)
        {
            raw = Clamp01(raw);
            if (!logarithmic)
            {
                return raw;
            }
            return (float)Math.Pow(raw, 1.0 / 1.8);
        }

        public static float DisplayToRaw(float display, bool logarithmic)
        {
            display = Clamp01(display);
            if (!logarithmic)
            {
                return display;
            }
            return (float)Math.Pow(display, 1.8);
        }

        private static float Clamp01(float v)
        {
            if (v < 0f) return 0f;
            if (v > 1f) return 1f;
            return v;
        }

        public List<AudioDeviceInfo> GetPlaybackDevicesSnapshot()
        {
            List<AudioDeviceInfo> result = new List<AudioDeviceInfo>();
            lock (_sync)
            {
                if (_enumerator == null)
                {
                    return result;
                }

                string defaultDeviceId = GetDefaultPlaybackDeviceIdLocked();

                IMMDeviceCollection collection = null;
                try
                {
                    int hr = _enumerator.EnumAudioEndpoints(EDataFlow.eRender, DeviceState.ACTIVE, out collection);
                    if (hr != 0 || collection == null)
                    {
                        return result;
                    }

                    uint count = 0;
                    collection.GetCount(out count);
                    for (uint i = 0; i < count; i++)
                    {
                        IMMDevice device = null;
                        try
                        {
                            if (collection.Item(i, out device) != 0 || device == null)
                            {
                                continue;
                            }

                            AudioDeviceInfo info = BuildDeviceInfo(device, defaultDeviceId);
                            if (info != null)
                            {
                                result.Add(info);
                            }
                        }
                        catch
                        {
                            // Skip transient device errors
                        }
                        finally
                        {
                            ReleaseCom(device);
                        }
                    }
                }
                finally
                {
                    ReleaseCom(collection);
                }
            }

            // Sort default device first, then alphabetically
            result.Sort(delegate(AudioDeviceInfo a, AudioDeviceInfo b)
            {
                if (a.IsDefault != b.IsDefault)
                {
                    return a.IsDefault ? -1 : 1;
                }
                return string.Compare(a.FriendlyName, b.FriendlyName, StringComparison.OrdinalIgnoreCase);
            });

            return result;
        }

        public void GetLivePeaks(out Dictionary<string, float> devicePeaks, out Dictionary<string, float> sessionPeaks)
        {
            devicePeaks = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
            sessionPeaks = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);

            lock (_sync)
            {
                if (_enumerator == null || _disposed)
                {
                    return;
                }

                IMMDeviceCollection collection = null;
                try
                {
                    if (_enumerator.EnumAudioEndpoints(EDataFlow.eRender, DeviceState.ACTIVE, out collection) != 0 || collection == null)
                    {
                        return;
                    }

                    uint count = 0;
                    collection.GetCount(out count);
                    for (uint i = 0; i < count; i++)
                    {
                        IMMDevice device = null;
                        try
                        {
                            if (collection.Item(i, out device) != 0 || device == null) continue;

                            string devId;
                            if (device.GetId(out devId) != 0 || string.IsNullOrEmpty(devId)) continue;

                            IAudioMeterInformation devMeter = ActivateInterface<IAudioMeterInformation>(device);
                            if (devMeter != null)
                            {
                                try
                                {
                                    float p = 0f;
                                    if (devMeter.GetPeakValue(out p) == 0)
                                    {
                                        devicePeaks[devId] = Clamp01(p);
                                    }
                                }
                                finally
                                {
                                    ReleaseCom(devMeter);
                                }
                            }

                            IAudioSessionManager2 mgr = ActivateInterface<IAudioSessionManager2>(device);
                            if (mgr != null)
                            {
                                IAudioSessionEnumerator enumer = null;
                                try
                                {
                                    if (mgr.GetSessionEnumerator(out enumer) == 0 && enumer != null)
                                    {
                                        int sc = 0;
                                        enumer.GetCount(out sc);
                                        for (int j = 0; j < sc; j++)
                                        {
                                            IAudioSessionControl2 ctrl = null;
                                            try
                                            {
                                                if (enumer.GetSession(j, out ctrl) != 0 || ctrl == null) continue;
                                                AudioSessionState st;
                                                if (ctrl.GetState(out st) != 0 || st != AudioSessionState.Active) continue;

                                                IAudioMeterInformation sMeter = ctrl as IAudioMeterInformation;
                                                if (sMeter == null) continue;

                                                float sp = 0f;
                                                if (sMeter.GetPeakValue(out sp) != 0) continue;
                                                sp = Clamp01(sp);
                                                if (sp <= 0.001f) continue;

                                                bool isSys = (ctrl.IsSystemSoundsSession() == 0);
                                                string groupKey;
                                                if (isSys)
                                                {
                                                    groupKey = "SYSTEM_SOUNDS";
                                                }
                                                else
                                                {
                                                    uint rawPid = 0;
                                                    ctrl.GetProcessId(out rawPid);
                                                    int pid = (int)rawPid;
                                                    if (!_pidGroupKeyCache.TryGetValue(pid, out groupKey))
                                                    {
                                                        string exePath = TryGetProcessPath(pid);
                                                        groupKey = !string.IsNullOrEmpty(exePath)
                                                            ? ("EXE:" + exePath.ToLowerInvariant())
                                                            : ("PID:" + pid.ToString());
                                                        if (_pidGroupKeyCache.Count > 256)
                                                        {
                                                            _pidGroupKeyCache.Clear();
                                                        }
                                                        _pidGroupKeyCache[pid] = groupKey;
                                                    }
                                                }

                                                string mapKey = devId + "|" + groupKey;
                                                float prev;
                                                if (!sessionPeaks.TryGetValue(mapKey, out prev) || sp > prev)
                                                {
                                                    sessionPeaks[mapKey] = sp;
                                                }
                                            }
                                            catch
                                            {
                                            }
                                            finally
                                            {
                                                ReleaseCom(ctrl);
                                            }
                                        }
                                    }
                                }
                                finally
                                {
                                    ReleaseCom(enumer);
                                    ReleaseCom(mgr);
                                }
                            }
                        }
                        catch
                        {
                        }
                        finally
                        {
                            ReleaseCom(device);
                        }
                    }
                }
                finally
                {
                    ReleaseCom(collection);
                }
            }
        }

        public AudioDeviceInfo GetDefaultDeviceSummary()
        {
            lock (_sync)
            {
                if (_enumerator == null)
                {
                    return null;
                }

                IMMDevice dev = null;
                try
                {
                    if (_enumerator.GetDefaultAudioEndpoint(EDataFlow.eRender, ERole.eMultimedia, out dev) != 0 || dev == null)
                    {
                        return null;
                    }

                    string id;
                    dev.GetId(out id);
                    AudioDeviceInfo info = new AudioDeviceInfo();
                    info.Id = id ?? string.Empty;
                    info.IsDefault = true;
                    info.FriendlyName = ReadDeviceProperty(dev, PropertyKeys.PKEY_Device_FriendlyName);
                    info.Description = ReadDeviceProperty(dev, PropertyKeys.PKEY_Device_DeviceDesc);
                    info.ShortName = BuildShortDeviceName(info.FriendlyName, info.Description);

                    IAudioEndpointVolume epVol = ActivateInterface<IAudioEndpointVolume>(dev);
                    if (epVol != null)
                    {
                        try
                        {
                            float rawVol = 0f;
                            bool muted = false;
                            epVol.GetMasterVolumeLevelScalar(out rawVol);
                            epVol.GetMute(out muted);
                            info.Volume = RawToDisplay(rawVol, UseLogarithmicVolume);
                            info.IsMuted = muted;
                        }
                        finally
                        {
                            ReleaseCom(epVol);
                        }
                    }

                    return info;
                }
                catch
                {
                    return null;
                }
                finally
                {
                    ReleaseCom(dev);
                }
            }
        }

        private string GetDefaultPlaybackDeviceIdLocked()
        {
            IMMDevice def = null;
            try
            {
                if (_enumerator.GetDefaultAudioEndpoint(EDataFlow.eRender, ERole.eMultimedia, out def) == 0 && def != null)
                {
                    string id;
                    if (def.GetId(out id) == 0)
                    {
                        return id ?? string.Empty;
                    }
                }
            }
            catch
            {
            }
            finally
            {
                ReleaseCom(def);
            }
            return string.Empty;
        }

        private AudioDeviceInfo BuildDeviceInfo(IMMDevice device, string defaultDeviceId)
        {
            string id = null;
            if (device.GetId(out id) != 0 || string.IsNullOrEmpty(id))
            {
                return null;
            }

            AudioDeviceInfo info = new AudioDeviceInfo();
            info.Id = id;
            info.IsDefault = string.Equals(id, defaultDeviceId, StringComparison.OrdinalIgnoreCase);
            info.FriendlyName = ReadDeviceProperty(device, PropertyKeys.PKEY_Device_FriendlyName);
            info.Description = ReadDeviceProperty(device, PropertyKeys.PKEY_Device_DeviceDesc);
            if (string.IsNullOrEmpty(info.FriendlyName))
            {
                info.FriendlyName = string.IsNullOrEmpty(info.Description) ? "Audio Output" : info.Description;
            }
            info.ShortName = BuildShortDeviceName(info.FriendlyName, info.Description);

            IAudioEndpointVolume epVol = ActivateInterface<IAudioEndpointVolume>(device);
            if (epVol != null)
            {
                try
                {
                    float rawVol = 0f;
                    bool muted = false;
                    epVol.GetMasterVolumeLevelScalar(out rawVol);
                    epVol.GetMute(out muted);
                    info.Volume = RawToDisplay(rawVol, UseLogarithmicVolume);
                    info.IsMuted = muted;
                }
                finally
                {
                    ReleaseCom(epVol);
                }
            }

            IAudioMeterInformation devMeter = ActivateInterface<IAudioMeterInformation>(device);
            if (devMeter != null)
            {
                try
                {
                    float peak = 0f;
                    if (devMeter.GetPeakValue(out peak) == 0)
                    {
                        info.Peak = Clamp01(peak);
                    }
                }
                finally
                {
                    ReleaseCom(devMeter);
                }
            }

            PopulateSessions(device, info);
            return info;
        }

        private void PopulateSessions(IMMDevice device, AudioDeviceInfo deviceInfo)
        {
            IAudioSessionManager2 sessionMgr = ActivateInterface<IAudioSessionManager2>(device);
            if (sessionMgr == null)
            {
                return;
            }

            IAudioSessionEnumerator sessionEnum = null;
            try
            {
                if (sessionMgr.GetSessionEnumerator(out sessionEnum) != 0 || sessionEnum == null)
                {
                    return;
                }

                int count = 0;
                sessionEnum.GetCount(out count);

                Dictionary<string, AppSessionInfo> grouped = new Dictionary<string, AppSessionInfo>(StringComparer.OrdinalIgnoreCase);

                for (int i = 0; i < count; i++)
                {
                    IAudioSessionControl2 ctrl = null;
                    try
                    {
                        if (sessionEnum.GetSession(i, out ctrl) != 0 || ctrl == null)
                        {
                            continue;
                        }

                        AudioSessionState state = AudioSessionState.Expired;
                        ctrl.GetState(out state);
                        if (state == AudioSessionState.Expired)
                        {
                            continue;
                        }

                        bool isSysSounds = (ctrl.IsSystemSoundsSession() == 0);
                        uint rawPid = 0;
                        ctrl.GetProcessId(out rawPid);
                        int pid = (int)rawPid;

                        if (!isSysSounds && pid <= 0)
                        {
                            continue;
                        }

                        string sessionDisplay = null;
                        ctrl.GetDisplayName(out sessionDisplay);

                        string exePath = isSysSounds ? string.Empty : TryGetProcessPath(pid);
                        string appName = ResolveAppDisplayName(isSysSounds, pid, exePath, sessionDisplay);

                        // Group sessions by executable path (or PID if path unavailable), keeping System Sounds separate
                        string groupKey;
                        if (isSysSounds)
                        {
                            groupKey = "SYSTEM_SOUNDS";
                        }
                        else if (!string.IsNullOrEmpty(exePath))
                        {
                            groupKey = "EXE:" + exePath.ToLowerInvariant();
                        }
                        else
                        {
                            groupKey = "PID:" + pid.ToString();
                        }

                        float rawVol = 1f;
                        bool muted = false;
                        ISimpleAudioVolume simpleVol = ctrl as ISimpleAudioVolume;
                        if (simpleVol != null)
                        {
                            simpleVol.GetMasterVolume(out rawVol);
                            simpleVol.GetMute(out muted);
                        }

                        float peak = 0f;
                        IAudioMeterInformation meter = ctrl as IAudioMeterInformation;
                        if (meter != null)
                        {
                            meter.GetPeakValue(out peak);
                        }

                        AppSessionInfo existing;
                        if (!grouped.TryGetValue(groupKey, out existing))
                        {
                            existing = new AppSessionInfo();
                            existing.GroupKey = groupKey;
                            existing.ProcessId = pid;
                            existing.DeviceId = deviceInfo.Id;
                            existing.DisplayName = appName;
                            existing.WindowTitle = isSysSounds ? string.Empty : TryGetWindowTitle(pid, exePath);
                            existing.ExePath = exePath;
                            existing.IsSystemSounds = isSysSounds;
                            existing.IsActive = (state == AudioSessionState.Active);
                            existing.Volume = RawToDisplay(rawVol, UseLogarithmicVolume);
                            existing.IsMuted = muted;
                            existing.Peak = Clamp01(peak);
                            existing.AppIcon = GetCachedAppIcon(isSysSounds, exePath);
                            if (pid > 0)
                            {
                                existing.RelatedProcessIds.Add(pid);
                            }
                            grouped[groupKey] = existing;
                        }
                        else
                        {
                            if (state == AudioSessionState.Active)
                            {
                                existing.IsActive = true;
                            }
                            if (peak > existing.Peak)
                            {
                                existing.Peak = Clamp01(peak);
                            }
                            if (pid > 0 && !existing.RelatedProcessIds.Contains(pid))
                            {
                                existing.RelatedProcessIds.Add(pid);
                                if (string.IsNullOrEmpty(existing.WindowTitle) && !isSysSounds)
                                {
                                    existing.WindowTitle = TryGetWindowTitle(pid, exePath);
                                }
                            }
                        }
                    }
                    catch
                    {
                        // Ignore dying sessions
                    }
                    finally
                    {
                        ReleaseCom(ctrl);
                    }
                }

                foreach (AppSessionInfo app in grouped.Values)
                {
                    deviceInfo.Sessions.Add(app);
                }

                // Sort: Active apps first, System Sounds last, then alphabetical
                deviceInfo.Sessions.Sort(delegate(AppSessionInfo a, AppSessionInfo b)
                {
                    if (a.IsSystemSounds != b.IsSystemSounds)
                    {
                        return a.IsSystemSounds ? 1 : -1;
                    }
                    if (a.IsActive != b.IsActive)
                    {
                        return a.IsActive ? -1 : 1;
                    }
                    return string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
                });
            }
            finally
            {
                ReleaseCom(sessionEnum);
                ReleaseCom(sessionMgr);
            }
        }

        public bool SetDefaultDevice(string deviceId)
        {
            if (string.IsNullOrEmpty(deviceId))
            {
                return false;
            }

            lock (_sync)
            {
                if (_policyConfig == null)
                {
                    try
                    {
                        _policyConfig = (IPolicyConfigWin7)new PolicyConfigClientComObject();
                    }
                    catch
                    {
                        return false;
                    }
                }

                try
                {
                    int hr1 = _policyConfig.SetDefaultEndpoint(deviceId, ERole.eConsole);
                    int hr2 = _policyConfig.SetDefaultEndpoint(deviceId, ERole.eMultimedia);
                    int hr3 = _policyConfig.SetDefaultEndpoint(deviceId, ERole.eCommunications);
                    return hr1 == 0 || hr2 == 0 || hr3 == 0;
                }
                catch
                {
                    return false;
                }
            }
        }

        public void SetDeviceVolume(string deviceId, float displayVolume)
        {
            float raw = DisplayToRaw(displayVolume, UseLogarithmicVolume);
            lock (_sync)
            {
                IMMDevice device = GetDeviceByIdLocked(deviceId);
                if (device == null) return;
                IAudioEndpointVolume epVol = null;
                try
                {
                    epVol = ActivateInterface<IAudioEndpointVolume>(device);
                    if (epVol != null)
                    {
                        Guid ctx = Guid.Empty;
                        epVol.SetMasterVolumeLevelScalar(raw, ref ctx);
                        if (raw > 0.001f)
                        {
                            bool muted;
                            if (epVol.GetMute(out muted) == 0 && muted)
                            {
                                epVol.SetMute(false, ref ctx);
                            }
                        }
                    }
                }
                finally
                {
                    ReleaseCom(epVol);
                    ReleaseCom(device);
                }
            }
        }

        public void SetDeviceMute(string deviceId, bool mute)
        {
            lock (_sync)
            {
                IMMDevice device = GetDeviceByIdLocked(deviceId);
                if (device == null) return;
                IAudioEndpointVolume epVol = null;
                try
                {
                    epVol = ActivateInterface<IAudioEndpointVolume>(device);
                    if (epVol != null)
                    {
                        Guid ctx = Guid.Empty;
                        epVol.SetMute(mute, ref ctx);
                    }
                }
                finally
                {
                    ReleaseCom(epVol);
                    ReleaseCom(device);
                }
            }
        }

        public void AdjustDefaultVolume(float deltaDisplay)
        {
            AudioDeviceInfo def = GetDefaultDeviceSummary();
            if (def == null || string.IsNullOrEmpty(def.Id))
            {
                return;
            }
            float next = Clamp01(def.Volume + deltaDisplay);
            SetDeviceVolume(def.Id, next);
        }

        public void ToggleDefaultMute()
        {
            AudioDeviceInfo def = GetDefaultDeviceSummary();
            if (def == null || string.IsNullOrEmpty(def.Id))
            {
                return;
            }
            SetDeviceMute(def.Id, !def.IsMuted);
        }

        public void SetAppVolume(string deviceId, AppSessionInfo app, float displayVolume)
        {
            if (app == null || string.IsNullOrEmpty(deviceId)) return;
            float raw = DisplayToRaw(displayVolume, UseLogarithmicVolume);
            ForEachMatchingSession(deviceId, app, delegate(IAudioSessionControl2 ctrl)
            {
                ISimpleAudioVolume vol = ctrl as ISimpleAudioVolume;
                if (vol != null)
                {
                    Guid ctx = Guid.Empty;
                    vol.SetMasterVolume(raw, ref ctx);
                    if (raw > 0.001f)
                    {
                        bool muted;
                        if (vol.GetMute(out muted) == 0 && muted)
                        {
                            vol.SetMute(false, ref ctx);
                        }
                    }
                }
            });
        }

        public void SetAppMute(string deviceId, AppSessionInfo app, bool mute)
        {
            if (app == null || string.IsNullOrEmpty(deviceId)) return;
            ForEachMatchingSession(deviceId, app, delegate(IAudioSessionControl2 ctrl)
            {
                ISimpleAudioVolume vol = ctrl as ISimpleAudioVolume;
                if (vol != null)
                {
                    Guid ctx = Guid.Empty;
                    vol.SetMute(mute, ref ctx);
                }
            });
        }

        public bool MoveAppToDevice(AppSessionInfo app, string targetDeviceId)
        {
            if (app == null || app.IsSystemSounds)
            {
                return false;
            }

            // Validate targetDeviceId exists if non-empty (prevents silent routing to invalid endpoint)
            if (!string.IsNullOrEmpty(targetDeviceId))
            {
                lock (_sync)
                {
                    IMMDevice check = GetDeviceByIdLocked(targetDeviceId);
                    if (check == null)
                    {
                        return false;
                    }
                    ReleaseCom(check);
                }
            }

            bool anySuccess = false;
            List<int> pids = new List<int>();
            if (app.RelatedProcessIds != null && app.RelatedProcessIds.Count > 0)
            {
                pids.AddRange(app.RelatedProcessIds);
            }
            else if (app.ProcessId > 0)
            {
                pids.Add(app.ProcessId);
            }

            for (int i = 0; i < pids.Count; i++)
            {
                if (_policyRouter.SetAppOutputDevice(pids[i], targetDeviceId))
                {
                    anySuccess = true;
                }
            }

            return anySuccess;
        }

        public bool ResetAppToDefaultDevice(AppSessionInfo app)
        {
            return MoveAppToDevice(app, null);
        }

        private void ForEachMatchingSession(string deviceId, AppSessionInfo app, Action<IAudioSessionControl2> action)
        {
            lock (_sync)
            {
                IMMDevice device = GetDeviceByIdLocked(deviceId);
                if (device == null) return;

                IAudioSessionManager2 mgr = null;
                IAudioSessionEnumerator enumer = null;
                try
                {
                    mgr = ActivateInterface<IAudioSessionManager2>(device);
                    if (mgr == null || mgr.GetSessionEnumerator(out enumer) != 0 || enumer == null)
                    {
                        return;
                    }

                    int count = 0;
                    enumer.GetCount(out count);
                    for (int i = 0; i < count; i++)
                    {
                        IAudioSessionControl2 ctrl = null;
                        try
                        {
                            if (enumer.GetSession(i, out ctrl) != 0 || ctrl == null)
                            {
                                continue;
                            }

                            bool isSys = (ctrl.IsSystemSoundsSession() == 0);
                            if (app.IsSystemSounds)
                            {
                                if (isSys)
                                {
                                    action(ctrl);
                                }
                                continue;
                            }

                            if (isSys) continue;

                            uint pid = 0;
                            ctrl.GetProcessId(out pid);
                            bool match = (app.RelatedProcessIds != null && app.RelatedProcessIds.Contains((int)pid))
                                         || ((int)pid == app.ProcessId);

                            if (!match && !string.IsNullOrEmpty(app.ExePath))
                            {
                                string path = TryGetProcessPath((int)pid);
                                if (!string.IsNullOrEmpty(path) && string.Equals(path, app.ExePath, StringComparison.OrdinalIgnoreCase))
                                {
                                    match = true;
                                }
                            }

                            if (match)
                            {
                                action(ctrl);
                            }
                        }
                        catch
                        {
                        }
                        finally
                        {
                            ReleaseCom(ctrl);
                        }
                    }
                }
                finally
                {
                    ReleaseCom(enumer);
                    ReleaseCom(mgr);
                    ReleaseCom(device);
                }
            }
        }

        private IMMDevice GetDeviceByIdLocked(string deviceId)
        {
            if (_enumerator == null || string.IsNullOrEmpty(deviceId))
            {
                return null;
            }
            IMMDevice dev = null;
            if (_enumerator.GetDevice(deviceId, out dev) == 0)
            {
                return dev;
            }
            return null;
        }

        private static T ActivateInterface<T>(IMMDevice device) where T : class
        {
            if (device == null) return null;
            Guid iid = typeof(T).GUID;
            object obj = null;
            if (device.Activate(ref iid, NativeMethods.CLSCTX_ALL, IntPtr.Zero, out obj) == 0)
            {
                return obj as T;
            }
            return null;
        }

        private static string ReadDeviceProperty(IMMDevice device, PROPERTYKEY key)
        {
            IPropertyStore store = null;
            PropVariant pv = new PropVariant();
            try
            {
                if (device.OpenPropertyStore(STGM.STGM_READ, out store) != 0 || store == null)
                {
                    return string.Empty;
                }
                if (store.GetValue(ref key, out pv) == 0 && pv.pwszVal != IntPtr.Zero)
                {
                    // VT_LPWSTR == 31
                    if (pv.varType == 31)
                    {
                        return Marshal.PtrToStringUni(pv.pwszVal) ?? string.Empty;
                    }
                }
            }
            catch
            {
            }
            finally
            {
                try { NativeMethods.PropVariantClear(ref pv); } catch { }
                ReleaseCom(store);
            }
            return string.Empty;
        }

        private static string BuildShortDeviceName(string friendlyName, string description)
        {
            if (!string.IsNullOrEmpty(description) && description.Length <= 22)
            {
                return description;
            }
            if (string.IsNullOrEmpty(friendlyName))
            {
                return "Output";
            }
            int paren = friendlyName.IndexOf('(');
            if (paren > 2)
            {
                string prefix = friendlyName.Substring(0, paren).Trim();
                if (prefix.Length >= 3)
                {
                    return prefix;
                }
            }
            return friendlyName.Length > 24 ? friendlyName.Substring(0, 22) + "..." : friendlyName;
        }

        private static string TryGetWindowTitle(int pid, string exePath)
        {
            string title = string.Empty;
            if (pid > 0)
            {
                try
                {
                    using (Process p = Process.GetProcessById(pid))
                    {
                        title = p.MainWindowTitle;
                    }
                }
                catch
                {
                }
            }

            // Browsers (Brave/Chrome/Edge) run audio in a background utility process with no MainWindowTitle;
            // look up the sibling main browser process title if needed.
            if (string.IsNullOrWhiteSpace(title) && !string.IsNullOrEmpty(exePath))
            {
                try
                {
                    string procName = Path.GetFileNameWithoutExtension(exePath);
                    if (!string.IsNullOrEmpty(procName))
                    {
                        Process[] siblings = Process.GetProcessesByName(procName);
                        for (int i = 0; i < siblings.Length; i++)
                        {
                            using (siblings[i])
                            {
                                if (string.IsNullOrWhiteSpace(title))
                                {
                                    try
                                    {
                                        string t = siblings[i].MainWindowTitle;
                                        if (!string.IsNullOrWhiteSpace(t))
                                        {
                                            title = t;
                                        }
                                    }
                                    catch
                                    {
                                    }
                                }
                            }
                        }
                    }
                }
                catch
                {
                }
            }

            if (string.IsNullOrWhiteSpace(title)) return string.Empty;
            title = title.Trim();
            string[] suffixes = new string[] { " - Google Chrome", " - Brave", " - Microsoft Edge", " - Mozilla Firefox", " - Opera", " - Vivaldi" };
            for (int i = 0; i < suffixes.Length; i++)
            {
                if (title.EndsWith(suffixes[i], StringComparison.OrdinalIgnoreCase) && title.Length > suffixes[i].Length)
                {
                    title = title.Substring(0, title.Length - suffixes[i].Length).Trim();
                    break;
                }
            }
            return title;
        }

        private static string TryGetProcessPath(int pid)
        {
            if (pid <= 0) return string.Empty;
            IntPtr hProc = NativeMethods.OpenProcess(NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (hProc == IntPtr.Zero)
            {
                return string.Empty;
            }
            try
            {
                StringBuilder sb = new StringBuilder(1024);
                int size = sb.Capacity;
                if (NativeMethods.QueryFullProcessImageName(hProc, 0, sb, ref size))
                {
                    return sb.ToString();
                }
            }
            catch
            {
            }
            finally
            {
                NativeMethods.CloseHandle(hProc);
            }
            return string.Empty;
        }

        private static string ResolveAppDisplayName(bool isSysSounds, int pid, string exePath, string sessionDisplay)
        {
            if (isSysSounds)
            {
                return "System Sounds";
            }

            if (!string.IsNullOrEmpty(sessionDisplay) && !sessionDisplay.StartsWith("@", StringComparison.Ordinal))
            {
                return sessionDisplay.Trim();
            }

            if (!string.IsNullOrEmpty(exePath))
            {
                try
                {
                    FileVersionInfo fvi = FileVersionInfo.GetVersionInfo(exePath);
                    if (!string.IsNullOrEmpty(fvi.FileDescription))
                    {
                        return fvi.FileDescription.Trim();
                    }
                    if (!string.IsNullOrEmpty(fvi.ProductName))
                    {
                        return fvi.ProductName.Trim();
                    }
                }
                catch
                {
                }

                try
                {
                    string fileName = Path.GetFileNameWithoutExtension(exePath);
                    if (!string.IsNullOrEmpty(fileName))
                    {
                        return char.ToUpperInvariant(fileName[0]) + fileName.Substring(1);
                    }
                }
                catch
                {
                }
            }

            try
            {
                using (Process p = Process.GetProcessById(pid))
                {
                    if (!string.IsNullOrEmpty(p.MainWindowTitle))
                    {
                        return p.MainWindowTitle;
                    }
                    return p.ProcessName;
                }
            }
            catch
            {
                return "Application (" + pid.ToString() + ")";
            }
        }

        private Image GetCachedAppIcon(bool isSysSounds, string exePath)
        {
            string key = isSysSounds ? "__SYSTEM_SOUNDS__" : (exePath ?? string.Empty);
            Image cached;
            if (_iconCache.TryGetValue(key, out cached))
            {
                return cached;
            }

            Image img = null;
            if (!isSysSounds && !string.IsNullOrEmpty(exePath) && File.Exists(exePath))
            {
                try
                {
                    using (Icon ico = Icon.ExtractAssociatedIcon(exePath))
                    {
                        if (ico != null)
                        {
                            using (Bitmap rawBmp = ico.ToBitmap())
                            {
                                img = new Bitmap(rawBmp, new Size(24, 24));
                            }
                        }
                    }
                }
                catch
                {
                }
            }

            if (img == null)
            {
                img = GravityTheme.CreateFallbackAppBadge(isSysSounds);
            }

            _iconCache[key] = img;
            return img;
        }

        private static void ReleaseCom(object comObj)
        {
            if (comObj != null && Marshal.IsComObject(comObj))
            {
                try
                {
                    Marshal.ReleaseComObject(comObj);
                }
                catch
                {
                }
            }
        }

        private void RaiseTopologyChanged()
        {
            if (_disposed) return;
            EventHandler handler = AudioTopologyChanged;
            if (handler != null)
            {
                try { handler(this, EventArgs.Empty); } catch { }
            }
        }

        void IMMNotificationClient.OnDeviceStateChanged(string pwstrDeviceId, DeviceState dwNewState)
        {
            RaiseTopologyChanged();
        }

        void IMMNotificationClient.OnDeviceAdded(string pwstrDeviceId)
        {
            RaiseTopologyChanged();
        }

        void IMMNotificationClient.OnDeviceRemoved(string pwstrDeviceId)
        {
            RaiseTopologyChanged();
        }

        void IMMNotificationClient.OnDefaultDeviceChanged(EDataFlow flow, ERole role, string pwstrDefaultDeviceId)
        {
            if (flow == EDataFlow.eRender && role == ERole.eMultimedia)
            {
                RaiseTopologyChanged();
            }
        }

        void IMMNotificationClient.OnPropertyValueChanged(string pwstrDeviceId, PROPERTYKEY key)
        {
            // Ignore noisy property events
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            lock (_sync)
            {
                if (_enumerator != null)
                {
                    try { _enumerator.UnregisterEndpointNotificationCallback(this); } catch { }
                    ReleaseCom(_enumerator);
                    _enumerator = null;
                }
                ReleaseCom(_policyConfig);
                _policyConfig = null;
            }

            foreach (Image img in _iconCache.Values)
            {
                try { img.Dispose(); } catch { }
            }
            _iconCache.Clear();
        }
    }
}
