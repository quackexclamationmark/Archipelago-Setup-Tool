using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class HKManualDL : MonoBehaviour
{
    public FileDownloader downloader;

    [Header("HOLLOW KNIGHT FILES")]
    public FileDownloader.FileData hollowknightAP;
    public FileDownloader.FileData hollowknightLumafly;

    [Header("GAME FOLDER NAME")]
    public string steamGameFolderName = "Hollow Knight";

    [Header("FEATURE TOGGLES")]
    public Toggle installAPModToggle;
    public Toggle installAPModMapToggle;
    public Toggle installLumaflyToggle;

    [Header("CONFIRMATION PANEL")]
    public GameObject confirmationPanel;
    public TextMeshProUGUI confirmationMessage;
    public Button confirmButton;
    public Button cancelButton;

    [Header("INFO PANEL")]
    public GameObject infoPanel;
    public TextMeshProUGUI infoText;
    public Button infoOkButton;

    [Header("LUMAFLY CONFIG (%AppData%\\Roaming\\HKModInstaller)")]
    [Tooltip("Name of Lumafly's settings file inside HKModInstaller. Check the real name on your PC.")]
    public string lumaflyConfigFileName = "InstallerConfig.json";
    public string lumaflyPreferredLanguage = "en";

    private const string LumaflyFileName = "Lumafly.exe";
    private const string ModsDirName = "mods";
    private const string LumaflyConfigDirName = "HKModInstaller";
    private const string ManifestFileName = "hk_installed_entries.txt";

    private const string LumaflyInstructions =
        "Lumafly will open, simply hit make sure that you have downpatched your game, then on Lumafly hit 'Launch modded'.";

    private static readonly string[] MapModFolders = new string[]
    {
        "Archipelago Map Mod",
        "Satchel",
        "RandomizerCore.Json",
        "RandomizerCore",
        "ConnectionMetadataInjector",
        "MagicUI",
        "MapChanger",
        "RandoMapCore",
        "RCPathfinder"
    };

    private string gamePath;
    private string pendingAction;
    private HKConfig remoteConfig;
    private bool configLoaded = false;
    private bool lastDownloadSuccess = false;
    private bool lastSingleFileSuccess = false;
    private bool lastZipInstallSuccess = false;

    private float infoDefaultFontSize = 36f;
    private bool infoDefaultAutoSizing = false;
    private TextMeshProUGUI okButtonText;
    private string okDefaultLabel = "OK";

    [System.Serializable]
    public class HKConfig
    {
        public string hollowknightAP;
        public string hollowknightLumafly;

        public string[] steamSearchPaths;
    }

    void Start()
    {
        StartCoroutine(LoadRemoteConfig());

        if (confirmationPanel != null)
            confirmationPanel.SetActive(false);

        if (confirmButton != null)
            confirmButton.onClick.AddListener(OnConfirm);

        if (cancelButton != null)
            cancelButton.onClick.AddListener(OnCancel);

        if (infoPanel != null)
            infoPanel.SetActive(false);

        if (infoOkButton != null)
            infoOkButton.onClick.AddListener(CloseInfoPanel);

        if (installAPModToggle != null)
        {
            installAPModToggle.isOn = true;
            installAPModToggle.onValueChanged.AddListener(OnApModToggleChanged);
        }

        if (installAPModMapToggle != null)
            installAPModMapToggle.isOn = false; // disabled by default

        if (installLumaflyToggle != null)
            installLumaflyToggle.isOn = true;

        OnApModToggleChanged(installAPModToggle != null && installAPModToggle.isOn);

        if (infoText != null)
        {
            infoDefaultFontSize = infoText.fontSize;
            infoDefaultAutoSizing = infoText.enableAutoSizing;
        }

        if (infoOkButton != null)
        {
            okButtonText = infoOkButton.GetComponentInChildren<TextMeshProUGUI>();
            if (okButtonText != null)
                okDefaultLabel = okButtonText.text;
        }
    }

    // The map mod comes from the AP mod zip, so it only makes sense when the AP mod is selected
    void OnApModToggleChanged(bool apModOn)
    {
        if (installAPModMapToggle == null)
            return;

        installAPModMapToggle.interactable = apModOn;

        if (!apModOn)
            installAPModMapToggle.isOn = false;
    }

    void SetUrlIfNotEmpty(FileDownloader.FileData data, string url)
    {
        if (data != null && !string.IsNullOrEmpty(url))
            data.url = url;
    }

    void ApplyConfig()
    {
        if (remoteConfig == null)
            return;

        SetUrlIfNotEmpty(hollowknightAP, remoteConfig.hollowknightAP);
        SetUrlIfNotEmpty(hollowknightLumafly, remoteConfig.hollowknightLumafly);
    }

    // =====================================================================
    // CONFIRMATION
    // =====================================================================

    public void RunSetup()
    {
        ShowConfirmation("Are you sure you want to setup?", "Setup");
    }

    // Hook this on the "Revert" button
    public void RunRevert()
    {
        ShowConfirmation("Are you sure you want to remove everything that the setup installed?", "Revert");
    }

    private void ShowConfirmation(string message, string action)
    {
        pendingAction = action;
        if (confirmationMessage != null)
            confirmationMessage.text = message;
        if (confirmationPanel != null)
            confirmationPanel.SetActive(true);
    }

    private void OnConfirm()
    {
        if (confirmationPanel != null)
            confirmationPanel.SetActive(false);

        switch (pendingAction)
        {
            case "Setup":
                ExecuteSetup();
                break;
            case "Revert":
                ExecuteRevert();
                break;
        }
    }

    private void OnCancel()
    {
        if (confirmationPanel != null)
            confirmationPanel.SetActive(false);
        pendingAction = "";
    }

    // =====================================================================
    // SETUP
    // =====================================================================

    private void ExecuteSetup()
    {
        gamePath = GetGamePath();

        bool apmod = installAPModToggle != null && installAPModToggle.isOn;
        bool apmodMap = apmod && installAPModMapToggle != null && installAPModMapToggle.isOn;
        bool lumafly = installLumaflyToggle != null && installLumaflyToggle.isOn;

        if (!apmod && !lumafly)
        {
            ShowInfo("Please select at least one component to install.");
            return;
        }

        if (string.IsNullOrEmpty(gamePath) || !Directory.Exists(gamePath))
        {
            ShowInfo("Game not found on Steam. Please check your installation.");
            return;
        }

        StartCoroutine(SetupRoutine(apmod, apmodMap, lumafly));
    }

    IEnumerator SetupRoutine(bool apmod, bool apmodMap, bool lumafly)
    {
        // Shown right after the user confirmed
        if (lumafly)
            yield return LumaflyInstructionsCountdown();

        yield return InstallFlow(apmod, apmodMap, lumafly);
    }

    // Shows the instructions with a 5 s countdown on the OK button (not clickable during it),
    // then waits for the user to press OK.
    IEnumerator LumaflyInstructionsCountdown()
    {
        if (infoPanel == null || infoText == null)
            yield break;

        ShowInfo(LumaflyInstructions);
        infoText.enableAutoSizing = false;
        infoText.fontSize = 22f;

        if (infoOkButton != null)
            infoOkButton.interactable = false;

        for (int i = 5; i >= 1; i--)
        {
            SetOkLabel(i.ToString());
            yield return new WaitForSeconds(1f);
        }

        SetOkLabel(okDefaultLabel);

        if (infoOkButton != null)
            infoOkButton.interactable = true;

        // Wait until the user presses OK (it closes the panel)
        while (infoPanel != null && infoPanel.activeSelf)
            yield return null;
    }

    void SetOkLabel(string label)
    {
        if (okButtonText != null)
            okButtonText.text = label;
    }

    IEnumerator InstallFlow(bool apmod, bool apmodMap, bool lumafly)
    {
        while (!configLoaded)
            yield return null;

        CleanupProcesses();

        // 1) AP mod (zip -> content of its sub-folder goes into <game>\hollow_knight_Data\Managed\mods)
        if (apmod)
        {
            ShowInfo(apmodMap ? "Installing AP mod (with map mod)..." : "Installing AP mod...");

            yield return InstallApModZip(apmodMap);

            if (!lastZipInstallSuccess)
                yield break;
        }

        // 2) Lumafly: write its config first, then download Lumafly.exe into the game folder, then launch it
        if (lumafly)
        {
            ShowInfo("Preparing Lumafly...");

            if (!WriteLumaflyConfig())
                yield break;

            yield return InstallSingleFile(hollowknightLumafly, LumaflyFileName, gamePath, LumaflyFileName);

            if (!lastSingleFileSuccess)
            {
                ShowInfo("ERROR: Lumafly download failed!");
                yield break;
            }

            Process p = LaunchProcess(Path.Combine(gamePath, LumaflyFileName), gamePath);

            if (p == null)
                yield break;
        }

        ShowInfo("Installation complete!");
    }

    IEnumerator InstallApModZip(bool keepMapMod)
    {
        lastZipInstallSuccess = false;

        if (hollowknightAP == null || string.IsNullOrEmpty(hollowknightAP.url))
        {
            ShowInfo("ERROR: AP mod URL is empty!");
            yield break;
        }

        string extractPath = Path.Combine(Application.persistentDataPath, "HKAPTemp");
        SafeDeleteDirectory(extractPath);

        yield return downloader.DownloadAndExtract(hollowknightAP, Application.persistentDataPath, extractPath);

        if (!Directory.Exists(extractPath))
        {
            ShowInfo("ERROR: AP mod download failed!");
            yield break;
        }

        try
        {
            // The mods are inside a sub-folder of the zip
            string contentRoot = GetZipContentRoot(extractPath);

            // Map mod toggle off -> drop the map mod folders
            if (!keepMapMod)
                RemoveMapModFolders(contentRoot);

            string modsDir = GetModsPath();
            Directory.CreateDirectory(modsDir); // created if it does not exist

            List<string> installedEntries = new List<string>();

            foreach (string dir in Directory.GetDirectories(contentRoot))
            {
                string name = Path.GetFileName(dir);
                string dest = Path.Combine(modsDir, name);

                if (Directory.Exists(dest))
                    Directory.Delete(dest, true);

                CopyDirectory(dir, dest);
                installedEntries.Add(name);
            }

            foreach (string file in Directory.GetFiles(contentRoot))
            {
                string name = Path.GetFileName(file);
                File.Copy(file, Path.Combine(modsDir, name), true);
                installedEntries.Add(name);
            }

            SaveManifest(installedEntries);

            UnityEngine.Debug.Log("AP mod installed in: " + modsDir);
            lastZipInstallSuccess = true;
        }
        catch (System.Exception e)
        {
            UnityEngine.Debug.LogError("Failed to install AP mod: " + e.Message);
            ShowInfo("ERROR: Failed to install AP mod.\n" + e.Message);
        }

        SafeDeleteDirectory(extractPath);
    }

    // If the zip holds a single sub-folder (and no loose files), its content is what we want.
    // Otherwise we use the first sub-folder, and as a last resort the extraction root.
    string GetZipContentRoot(string extractPath)
    {
        string[] dirs = Directory.GetDirectories(extractPath);
        string[] files = Directory.GetFiles(extractPath);

        if (dirs.Length == 1 && files.Length == 0)
            return dirs[0];

        if (dirs.Length > 0 && files.Length == 0)
            return dirs[0];

        return extractPath;
    }

    void RemoveMapModFolders(string root)
    {
        foreach (string dir in Directory.GetDirectories(root))
        {
            string name = Path.GetFileName(dir);

            foreach (string mapFolder in MapModFolders)
            {
                if (string.Equals(name, mapFolder, StringComparison.OrdinalIgnoreCase))
                {
                    SafeDeleteDirectory(dir);
                    break;
                }
            }
        }
    }

    // =====================================================================
    // LUMAFLY CONFIG
    // =====================================================================

    // Writes the Managed folder path in %AppData%\Roaming\HKModInstaller\<config file>.
    // The folder / file is created if needed. If the file already exists only the
    // "ManagedFolder" line is changed so the other Lumafly settings are kept.
    bool WriteLumaflyConfig()
    {
        try
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), LumaflyConfigDirName);
            Directory.CreateDirectory(dir);

            string configPath = Path.Combine(dir, lumaflyConfigFileName);
            string managedLine = "\"ManagedFolder\": \"" + JsonEscape(GetManagedPath()) + "\"";

            string content = null;

            if (File.Exists(configPath))
            {
                string existing = File.ReadAllText(configPath);
                Regex managedRegex = new Regex("\"ManagedFolder\"\\s*:\\s*\"(?:[^\"\\\\]|\\\\.)*\"");

                if (managedRegex.IsMatch(existing))
                {
                    content = managedRegex.Replace(existing, m => managedLine, 1);
                }
                else
                {
                    int brace = existing.IndexOf('{');
                    if (brace >= 0)
                        content = existing.Insert(brace + 1, "\n  " + managedLine + ",");
                }
            }

            if (content == null)
                content = BuildDefaultLumaflyConfig(dir, managedLine);

            File.WriteAllText(configPath, content, new UTF8Encoding(false));
            UnityEngine.Debug.Log("Lumafly config written: " + configPath);
            return true;
        }
        catch (System.Exception e)
        {
            UnityEngine.Debug.LogError("Failed to write Lumafly config: " + e.Message);
            ShowInfo("ERROR: Failed to write the Lumafly config.\n" + e.Message);
            return false;
        }
    }

    string BuildDefaultLumaflyConfig(string dir, string managedLine)
    {
        string cacheFolder = Path.Combine(dir, "HKInstallerCache");

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("{");
        sb.AppendLine("  " + managedLine + ",");
        sb.AppendLine("  \"AutoRemoveUnusedDeps\": \"Never\",");
        sb.AppendLine("  \"WarnBeforeRemovingDependents\": true,");
        sb.AppendLine("  \"UseCustomModlinks\": false,");
        sb.AppendLine("  \"CustomModlinksUri\": \"\",");
        sb.AppendLine("  \"UseGithubMirror\": false,");
        sb.AppendLine("  \"GithubMirrorFormat\": \"\",");
        sb.AppendLine("  \"PreferredLanguage\": \"" + lumaflyPreferredLanguage + "\",");
        sb.AppendLine("  \"LowStorageMode\": false,");
        sb.AppendLine("  \"ExtraSpaceTaken\": \"0 MB\",");
        sb.AppendLine("  \"RequiresWorkaroundClient\": false,");
        sb.AppendLine("  \"CacheFolder\": \"" + JsonEscape(cacheFolder) + "\"");
        sb.AppendLine("}");
        return sb.ToString();
    }

    string JsonEscape(string value)
    {
        return value.Replace("\\", "\\\\").Replace("\"", "\\\"");
    }

    // =====================================================================
    // REVERT
    // =====================================================================

    // Removes everything the setup installed: the mods/folders listed in the manifest,
    // the map mod folders and Lumafly.exe.
    private void ExecuteRevert()
    {
        gamePath = GetGamePath();

        if (string.IsNullOrEmpty(gamePath) || !Directory.Exists(gamePath))
        {
            ShowInfo("Game not found on Steam. Please check your installation.");
            return;
        }

        CleanupProcesses();

        try
        {
            string modsDir = GetModsPath();

            HashSet<string> entries = new HashSet<string>(LoadManifest(), StringComparer.OrdinalIgnoreCase);

            foreach (string mapFolder in MapModFolders)
                entries.Add(mapFolder);

            if (Directory.Exists(modsDir))
            {
                foreach (string name in entries)
                {
                    string path = Path.Combine(modsDir, name);

                    if (Directory.Exists(path))
                        Directory.Delete(path, true);
                    else if (File.Exists(path))
                        File.Delete(path);
                }
            }

            string lumaflyPath = Path.Combine(gamePath, LumaflyFileName);
            if (File.Exists(lumaflyPath))
                File.Delete(lumaflyPath);

            DeleteManifest();

            ShowInfo("Everything installed by the setup has been removed.");
        }
        catch (System.Exception e)
        {
            UnityEngine.Debug.LogError("Revert failed: " + e.Message);
            ShowInfo("ERROR: Revert failed.\n" + e.Message);
        }
    }

    // ---- manifest (list of the entries put in the mods folder) ----

    string ManifestPath()
    {
        return Path.Combine(Application.persistentDataPath, ManifestFileName);
    }

    void SaveManifest(List<string> newEntries)
    {
        try
        {
            HashSet<string> all = new HashSet<string>(LoadManifest(), StringComparer.OrdinalIgnoreCase);

            foreach (string e in newEntries)
                all.Add(e);

            File.WriteAllLines(ManifestPath(), new List<string>(all).ToArray());
        }
        catch (System.Exception e)
        {
            UnityEngine.Debug.LogWarning("Could not save manifest: " + e.Message);
        }
    }

    List<string> LoadManifest()
    {
        List<string> result = new List<string>();

        try
        {
            if (File.Exists(ManifestPath()))
            {
                foreach (string line in File.ReadAllLines(ManifestPath()))
                {
                    if (!string.IsNullOrWhiteSpace(line))
                        result.Add(line.Trim());
                }
            }
        }
        catch { }

        return result;
    }

    void DeleteManifest()
    {
        try
        {
            if (File.Exists(ManifestPath()))
                File.Delete(ManifestPath());
        }
        catch { }
    }

    // =====================================================================
    // PROCESSES
    // =====================================================================

    // Starts an executable. Returns null (after showing an error) if it could not be started.
    Process LaunchProcess(string exePath, string workingDir)
    {
        try
        {
            if (!File.Exists(exePath))
            {
                ShowInfo("ERROR: file not found:\n" + exePath);
                return null;
            }

            ProcessStartInfo startInfo = new ProcessStartInfo(exePath);
            startInfo.WorkingDirectory = workingDir;
            startInfo.UseShellExecute = true;

            Process p = Process.Start(startInfo);
            UnityEngine.Debug.Log("Launched: " + exePath);
            return p;
        }
        catch (System.Exception e)
        {
            ShowInfo("ERROR: " + Path.GetFileName(exePath) + " could not be launched.\n" + e.Message);
            return null;
        }
    }

    bool HasExitedSafe(Process p)
    {
        try { return p == null || p.HasExited; }
        catch { return true; }
    }

    void CleanupProcesses()
    {
        string[] names = new string[] { "Lumafly" };

        foreach (string name in names)
        {
            try
            {
                foreach (Process p in Process.GetProcessesByName(name))
                {
                    try { p.Kill(); } catch { }
                }
            }
            catch { }
        }
    }

    // =====================================================================
    // SINGLE FILE
    // =====================================================================

    IEnumerator InstallSingleFile(FileDownloader.FileData data, string defaultName, string targetDir, string forcedFileName = null)
    {
        lastSingleFileSuccess = false;

        if (data == null || string.IsNullOrEmpty(data.url))
        {
            UnityEngine.Debug.LogError("URL not set for " + defaultName);
            yield break;
        }

        string fileName = !string.IsNullOrEmpty(forcedFileName) ? forcedFileName : defaultName;

        string tempDir = Path.Combine(Application.persistentDataPath, "HKSingleTemp");
        SafeDeleteDirectory(tempDir);
        Directory.CreateDirectory(tempDir);

        string tempFile = Path.Combine(tempDir, fileName);

        yield return DownloadFile(data.url, tempFile);

        if (!lastDownloadSuccess || !File.Exists(tempFile))
        {
            SafeDeleteDirectory(tempDir);
            yield break;
        }

        try
        {
            Directory.CreateDirectory(targetDir);
            string target = Path.Combine(targetDir, fileName);

            File.Copy(tempFile, target, true);
            UnityEngine.Debug.Log("Installed " + fileName + " to " + target);
            lastSingleFileSuccess = true;
        }
        catch (System.Exception e)
        {
            UnityEngine.Debug.LogError("Failed to copy " + fileName + ": " + e.Message);
        }

        SafeDeleteDirectory(tempDir);
    }

    IEnumerator DownloadFile(string url, string savePath)
    {
        lastDownloadSuccess = false;

        UnityEngine.Debug.Log("Starting download from: " + url);

        try
        {
            string dir = Path.GetDirectoryName(savePath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            if (File.Exists(savePath))
                File.Delete(savePath);
        }
        catch (System.Exception e)
        {
            UnityEngine.Debug.LogWarning("Could not prepare download path: " + e.Message);
        }

        using (UnityEngine.Networking.UnityWebRequest request = UnityEngine.Networking.UnityWebRequest.Get(url))
        {
            request.downloadHandler = new UnityEngine.Networking.DownloadHandlerFile(savePath);

            yield return request.SendWebRequest();

            if (request.result != UnityEngine.Networking.UnityWebRequest.Result.Success)
            {
                UnityEngine.Debug.LogError("Download error: " + request.error);
                UnityEngine.Debug.LogError("Response code: " + request.responseCode);
            }
            else
            {
                lastDownloadSuccess = true;
                UnityEngine.Debug.Log("Download complete! File size: " + new System.IO.FileInfo(savePath).Length + " bytes");
            }
        }
    }

    // =====================================================================
    // UI
    // =====================================================================

    void ShowInfo(string message)
    {
        if (infoPanel == null || infoText == null)
            return;

        infoText.enableAutoSizing = infoDefaultAutoSizing;
        infoText.fontSize = infoDefaultFontSize;
        infoText.text = message;
        infoPanel.SetActive(true);
    }

    void CloseInfoPanel()
    {
        if (infoPanel != null)
            infoPanel.SetActive(false);
    }

    public void QuitLauncher()
    {
        Application.Quit();
    }

    // =====================================================================
    // FILE HELPERS
    // =====================================================================

    void SafeDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, true);
        }
        catch { }
    }

    // Copy (not move) so it also works when the temp folder and the game are on different drives
    void CopyDirectory(string source, string target)
    {
        Directory.CreateDirectory(target);

        foreach (string dir in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(target, Path.GetRelativePath(source, dir)));

        foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            string dest = Path.Combine(target, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            File.Copy(file, dest, true);
        }
    }

    // =====================================================================
    // PATHS / REMOTE CONFIG
    // =====================================================================

    string GetManagedPath()
    {
        return Path.Combine(gamePath, "hollow_knight_Data", "Managed");
    }

    string GetModsPath()
    {
        return Path.Combine(GetManagedPath(), ModsDirName);
    }

    string GetGamePath()
    {
        string[] quickPaths = new string[]
        {
            Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.ProgramFilesX86), "Steam", "steamapps", "common", steamGameFolderName),
            Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.ProgramFiles), "Steam", "steamapps", "common", steamGameFolderName),
        };

        foreach (string path in quickPaths)
        {
            try
            {
                if (Directory.Exists(path))
                {
                    UnityEngine.Debug.Log("Found Game (Steam) at: " + path);
                    return path;
                }
            }
            catch { }
        }

        if (remoteConfig != null && remoteConfig.steamSearchPaths != null)
        {
            try
            {
                foreach (System.IO.DriveInfo drive in System.IO.DriveInfo.GetDrives())
                {
                    if (drive.DriveType != System.IO.DriveType.Fixed)
                        continue;

                    foreach (string relativePath in remoteConfig.steamSearchPaths)
                    {
                        if (string.IsNullOrEmpty(relativePath))
                            continue;

                        try
                        {
                            string path = Path.Combine(drive.Name, relativePath, steamGameFolderName);
                            if (Directory.Exists(path))
                            {
                                UnityEngine.Debug.Log("Found Game (Steam, via remote config) at: " + path);
                                return path;
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        UnityEngine.Debug.LogWarning("Game (Steam) not found.");
        return "";
    }

    IEnumerator LoadRemoteConfig()
    {
        string url = "https://raw.githubusercontent.com/quackexclamationmark/Archipelago-Setup-Tool/refs/heads/main/RemoteConfig/config.json";

        UnityEngine.Networking.UnityWebRequest request = UnityEngine.Networking.UnityWebRequest.Get(url);
        yield return request.SendWebRequest();

        if (request.result != UnityEngine.Networking.UnityWebRequest.Result.Success)
        {
            UnityEngine.Debug.LogWarning("Config load failed: " + request.error);
            ApplyConfig();
            configLoaded = true;
            yield break;
        }

        try
        {
            remoteConfig = JsonUtility.FromJson<HKConfig>(request.downloadHandler.text);
            UnityEngine.Debug.Log("Remote config loaded successfully");
        }
        catch (System.Exception e)
        {
            UnityEngine.Debug.LogWarning("Config parsing failed: " + e.Message);
        }

        ApplyConfig();

        configLoaded = true;
    }
}