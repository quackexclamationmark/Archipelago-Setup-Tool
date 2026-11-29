using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class FTLManualDL : MonoBehaviour
{
    public FileDownloader downloader;

    [Header("FTL FILES (VANILLA)")]
    public FileDownloader.FileData ftlApworld;
    public FileDownloader.FileData ftlPreloaded;
    public FileDownloader.FileData ftlAP;
    public FileDownloader.FileData ftlHyperspace;

    [Header("FTL FILES (MV)")]
    public FileDownloader.FileData ftlmvAP;
    public FileDownloader.FileData ftlmvHyperspace;
    public FileDownloader.FileData ftlmvApworld;
    public FileDownloader.FileData ftlmvData;
    public FileDownloader.FileData ftlmvAssets;

    [Header("PLATFORM SELECTION")]
    public Button steamButton;
    public Button epicButton;
    public TextMeshProUGUI platformStatus;

    [Header("GAME FOLDER NAMES")]
    public string steamGameFolderName = "FTL Faster Than Light";
    public string epicGameFolderName = "FasterThanLight";

    [Header("VERSION SELECTION")]
    public Button ftlVanillaButton;
    public Button ftlMVButton;
    public TextMeshProUGUI modeStatus;

    [Header("FEATURE TOGGLES")]
    public Toggle installAPWorldToggle;
    public Toggle installPreloadedToggle;
    public Toggle installAPModToggle;
    public Toggle installHyperspaceToggle;

    [Header("REVERT OPTIONS")]
    public Toggle clearAPModsToggle;
    public Toggle fullClearToggle;

    [Header("CONFIRMATION PANEL")]
    public GameObject confirmationPanel;
    public TextMeshProUGUI confirmationMessage;
    public Button confirmButton;
    public Button cancelButton;

    [Header("INFO PANEL")]
    public GameObject infoPanel;
    public TextMeshProUGUI infoText;
    public Button infoOkButton;

    private const string GameExeName = "FTLGame.exe";
    private const string GameExeBackupName = "FTLGame_orig.exe";
    private const string GameDatName = "ftl.dat";
    private const string GameDatBackupName = "ftl.dat.vanilla";
    private const string FtlManDirName = "ftlman";
    private const string FtlManExeName = "ftlman.exe";
    private const string HyperspaceDllName = "Hyperspace.dll";
    private const float HyperspaceWaitTimeoutSeconds = 1000f;
    private const string HyperspaceInstructions =
        "The mod manager will open, simply make sure that on the left, all the mods are selected (highlighted in blue). Now select 1.23.1 on the Hyperspace option. Then hit 'Scan' and finally 'Apply' and you can start playing";
    private const string ApModFileName = "ArchipelagoFTL.ftl";
    private const string SteamAppId = "212680";

    private const string MvApModFileName = "FTLArchipelago-MV.ftl";

    private const string DefaultMvApUrl = "https://github.com/TheLiloji/FTLArchipelago/releases/download/v0.6.0-mv.1/FTLArchipelago-MV.ftl";
    private const string DefaultMvHyperspaceUrl = "https://github.com/TheLiloji/FTLArchipelago/releases/download/v0.6.0-mv.1/Hyperspace.dll";
    private const string DefaultMvApworldUrl = "https://github.com/TheLiloji/FTLArchipelago/releases/download/v0.6.0-mv.1/ftl_mv.apworld";

    private string ftlPath;
    private string pendingAction;
    private bool pendingFullClearConfirmation = false;
    private FTLConfig remoteConfig;
    private bool configLoaded = false;
    private bool isEpic = false;
    private bool lastApWorldInstallSuccess = false;
    private bool lastDownloadSuccess = false;
    private bool lastSingleFileSuccess = false;
    private bool isMV = false;

    private float infoDefaultFontSize = 36f;
    private bool infoDefaultAutoSizing = false;
    private TextMeshProUGUI okButtonText;
    private string okDefaultLabel = "OK";

    private bool IsMV
    {
        get { return isMV; }
    }

    [System.Serializable]
    public class FTLConfig
    {
        public string ftlApworld;
        public string ftlPreloaded;
        public string ftlAP;
        public string ftlHyperspace;

        public string ftlmvAP;
        public string ftlmvHyperspace;
        public string ftlmvApworld;
        public string ftlmvData;
        public string ftlmvAssets;

        public string[] steamSearchPaths;
        public string[] epicSearchPaths;
        public string[] apSearchPaths;
    }

    void Start()
    {
        if (steamButton != null)
            steamButton.onClick.AddListener(OnSteamButtonClicked);

        if (epicButton != null)
            epicButton.onClick.AddListener(OnEpicButtonClicked);

        SelectSteam();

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

        if (clearAPModsToggle != null)
            clearAPModsToggle.isOn = true;

        if (fullClearToggle != null)
            fullClearToggle.isOn = false;

        if (fullClearToggle != null)
            fullClearToggle.onValueChanged.AddListener(OnFullClearChanged);

        if (installAPWorldToggle != null)
            installAPWorldToggle.isOn = true;

        if (installPreloadedToggle != null)
            installPreloadedToggle.isOn = true;

        if (installAPModToggle != null)
            installAPModToggle.isOn = true;

        if (installHyperspaceToggle != null)
            installHyperspaceToggle.isOn = true;

        // Version buttons: Vanilla selected by default
        if (ftlVanillaButton != null)
            ftlVanillaButton.onClick.AddListener(OnVanillaButtonClicked);

        if (ftlMVButton != null)
            ftlMVButton.onClick.AddListener(OnMVButtonClicked);

        SelectVanilla();

        // Remember the default look of the info panel (restored after the Hyperspace countdown)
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

    // =====================================================================
    // VERSION SELECTION (Vanilla / MV buttons, same logic as the platform buttons)
    // =====================================================================

    void OnVanillaButtonClicked() { SelectVanilla(); }
    void OnMVButtonClicked() { SelectMV(); }

    void SelectVanilla()
    {
        isMV = false;
        UpdateModeStatus();
        UnityEngine.Debug.Log("Switched to FTL Vanilla");
    }

    void SelectMV()
    {
        isMV = true;
        UpdateModeStatus();
        UnityEngine.Debug.Log("Switched to FTL MV");
    }

    void UpdateModeStatus()
    {
        if (modeStatus != null)
            modeStatus.text = "Mode: " + (isMV ? "FTL MV" : "FTL Vanilla");
    }

    // =====================================================================
    // PLATFORM SELECTION
    // =====================================================================

    void OnSteamButtonClicked() { SelectSteam(); }
    void OnEpicButtonClicked() { SelectEpic(); }

    void SelectSteam()
    {
        isEpic = false;
        ftlPath = GetFTLPath();
        UpdatePlatformStatus();
        UnityEngine.Debug.Log("Switched to Steam - Path: " + ftlPath);
    }

    void SelectEpic()
    {
        isEpic = true;
        ftlPath = GetFTLPath();
        UpdatePlatformStatus();
        UnityEngine.Debug.Log("Switched to Epic - Path: " + ftlPath);
    }

    void UpdatePlatformStatus()
    {
        if (platformStatus != null)
        {
            string platform = isEpic ? "Epic Games" : "Steam";
            string status = string.IsNullOrEmpty(ftlPath) ? "Not Found" : "Found";
            platformStatus.text = $"Platform: {platform} \n {status}";
        }
    }

    void OnFullClearChanged(bool value)
    {
        if (clearAPModsToggle != null)
        {
            clearAPModsToggle.isOn = false;
            clearAPModsToggle.interactable = !value;
        }
    }

    void SetUrlIfNotEmpty(FileDownloader.FileData data, string url)
    {
        if (data != null && !string.IsNullOrEmpty(url))
            data.url = url;
    }

    void SetUrlIfEmpty(FileDownloader.FileData data, string url)
    {
        if (data != null && string.IsNullOrEmpty(data.url))
            data.url = url;
    }

    void ApplyFTLConfig()
    {
        if (remoteConfig != null)
        {
            SetUrlIfNotEmpty(ftlApworld, remoteConfig.ftlApworld);
            SetUrlIfNotEmpty(ftlPreloaded, remoteConfig.ftlPreloaded);
            SetUrlIfNotEmpty(ftlAP, remoteConfig.ftlAP);
            SetUrlIfNotEmpty(ftlHyperspace, remoteConfig.ftlHyperspace);

            SetUrlIfNotEmpty(ftlmvAP, remoteConfig.ftlmvAP);
            SetUrlIfNotEmpty(ftlmvHyperspace, remoteConfig.ftlmvHyperspace);
            SetUrlIfNotEmpty(ftlmvApworld, remoteConfig.ftlmvApworld);
            SetUrlIfNotEmpty(ftlmvData, remoteConfig.ftlmvData);
            SetUrlIfNotEmpty(ftlmvAssets, remoteConfig.ftlmvAssets);
        }

        // Fallbacks for the known MV release files
        SetUrlIfEmpty(ftlmvAP, DefaultMvApUrl);
        SetUrlIfEmpty(ftlmvHyperspace, DefaultMvHyperspaceUrl);
        SetUrlIfEmpty(ftlmvApworld, DefaultMvApworldUrl);
    }

    // Data currently selected according to the active version
    FileDownloader.FileData CurrentAP { get { return IsMV ? ftlmvAP : ftlAP; } }
    FileDownloader.FileData CurrentHyperspace { get { return IsMV ? ftlmvHyperspace : ftlHyperspace; } }
    FileDownloader.FileData CurrentApworld { get { return IsMV ? ftlmvApworld : ftlApworld; } }

    public void RunSetup()
    {
        ShowConfirmation("Are you sure you want to setup?", "Setup");
    }

    public void RevertAll()
    {
        ShowConfirmation("Are you sure you want to revert?", "Revert");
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
            case "ForceFullClear":
                ExecuteRevert();
                break;
        }
    }

    private void OnCancel()
    {
        if (confirmationPanel != null)
            confirmationPanel.SetActive(false);
        pendingFullClearConfirmation = false;
        pendingAction = "";
    }

    // =====================================================================
    // SETUP
    // =====================================================================

    private void ExecuteSetup()
    {
        ftlPath = GetFTLPath();

        bool preloaded = installPreloadedToggle != null && installPreloadedToggle.isOn;
        bool apmod = installAPModToggle != null && installAPModToggle.isOn;
        bool hyperspace = installHyperspaceToggle != null && installHyperspaceToggle.isOn;
        bool apworld = installAPWorldToggle != null && installAPWorldToggle.isOn;

        bool needsGamePath = preloaded || apmod || hyperspace;

        if (!needsGamePath && !apworld)
        {
            ShowInfo("Please select at least one component to install.");
            return;
        }

        if (needsGamePath && (string.IsNullOrEmpty(ftlPath) || !Directory.Exists(ftlPath)))
        {
            string platform = isEpic ? "Epic" : "Steam";
            ShowInfo("Game not found on " + platform + ". Please check your installation.");
            return;
        }

        StartCoroutine(SetupRoutine(apworld, needsGamePath, hyperspace));
    }

    IEnumerator SetupRoutine(bool apworld, bool needsGamePath, bool hyperspace)
    {
        // Hyperspace is installed through ftlman: show the instructions first
        if (hyperspace)
            yield return HyperspaceInstructionsCountdown();

        if (apworld && !needsGamePath)
            yield return APWorldOnlyFlow();
        else
            yield return InstallFlow();
    }

    // Shows the instructions with a 5..1 countdown on the OK button (not clickable during it),
    // then waits for the user to press OK.
    IEnumerator HyperspaceInstructionsCountdown()
    {
        if (infoPanel == null || infoText == null)
            yield break;

        ShowInfo(HyperspaceInstructions);
        infoText.enableAutoSizing = false;
        infoText.fontSize = 22f;

        if (infoOkButton != null)
            infoOkButton.interactable = false;

        for (int i = 10; i >= 1; i--)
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

    IEnumerator APWorldOnlyFlow()
    {
        yield return new WaitUntil(() => configLoaded);

        ShowInfo("Installing APWorld...");
        yield return new WaitForSeconds(1f);

        yield return InstallAPWorld();

        if (!lastApWorldInstallSuccess)
            yield break;

        ShowInfo("Installation complete!");
    }

    IEnumerator InstallFlow()
    {
        while (!configLoaded)
            yield return null;

        bool preloaded = installPreloadedToggle != null && installPreloadedToggle.isOn;
        bool apmod = installAPModToggle != null && installAPModToggle.isOn;
        bool hyperspace = installHyperspaceToggle != null && installHyperspaceToggle.isOn;
        bool apworld = installAPWorldToggle != null && installAPWorldToggle.isOn;

        // Mode is read once so that it cannot change mid-install
        bool mv = IsMV;
        FileDownloader.FileData apData = mv ? ftlmvAP : ftlAP;
        FileDownloader.FileData hyperspaceData = mv ? ftlmvHyperspace : ftlHyperspace;

        CleanupProcesses();

        // 1) Preloaded (zip -> content of the inner sub-folder goes into the game folder)
        //    The zip does not contain FTLGame.exe / ftl.dat, the original files are never renamed here.
        if (preloaded)
        {
            ShowInfo("Installing Preloaded files...");

            string extractPath = Path.Combine(Application.persistentDataPath, "FTLPreloadedTemp");
            SafeDeleteDirectory(extractPath);

            yield return downloader.DownloadAndExtract(ftlPreloaded, Application.persistentDataPath, extractPath);

            if (!Directory.Exists(extractPath))
            {
                ShowInfo("ERROR: Preloaded download failed!");
                yield break;
            }

            string[] subDirs = Directory.GetDirectories(extractPath);
            string sourceDir = subDirs.Length == 1 ? subDirs[0] : extractPath;

            UnityEngine.Debug.Log("Preloaded source folder: " + sourceDir);

            MoveDirectory(sourceDir, ftlPath);
            SafeDeleteDirectory(extractPath);

            UnityEngine.Debug.Log("Preloaded installed successfully!");
        }

        // 2) AP mod (single file -> ftlman\mods)
        //    In MV mode, the data + assets zips are installed by the same "AP mod" toggle.
        List<string> installedModFiles = new List<string>();

        if (apmod)
        {
            ShowInfo(mv ? "Installing AP mod (MV)..." : "Installing AP mod...");

            string modsDir = Path.Combine(ftlPath, FtlManDirName, "mods");

            // MV: saved under the exact name used in modorder.json
            yield return InstallSingleFile(apData, mv ? MvApModFileName : "ftl.dat", modsDir, mv ? MvApModFileName : null);

            if (!lastSingleFileSuccess)
            {
                ShowInfo("ERROR: AP mod download failed!");
                yield break;
            }

            CreateVersionFile(apData.url, mv);

            if (mv)
            {
                ShowInfo("Installing MV assets...");
                yield return InstallSingleFile(ftlmvAssets, "ftlmv_assets.zip", modsDir);

                if (!lastSingleFileSuccess)
                {
                    ShowInfo("ERROR: MV assets download failed!");
                    yield break;
                }

                ShowInfo("Installing MV data...");
                yield return InstallSingleFile(ftlmvData, "ftlmv_data.zip", modsDir);

                if (!lastSingleFileSuccess)
                {
                    ShowInfo("ERROR: MV data download failed!");
                    yield break;
                }

                // Exact order required at the top of modorder.json
                // (names come from FileData.fileName, or from the download URL)
                installedModFiles.Add(ResolveFileName(ftlmvAssets, "ftlmv_assets.zip"));
                installedModFiles.Add(ResolveFileName(ftlmvData, "ftlmv_data.zip"));
                installedModFiles.Add(MvApModFileName);
            }
            else
            {
                installedModFiles.Add(ApModFileName);
            }
        }

        // 3) APWorld
        if (apworld)
        {
            ShowInfo("Installing APWorld...");
            yield return InstallAPWorld();
        }

        // 4) Config files (before ftlman is opened)
        try
        {
            WriteSettingsJson();

            if (apmod)
                WriteModOrderJson(installedModFiles, mv);
        }
        catch (System.Exception e)
        {
            UnityEngine.Debug.LogError("Failed to write FTL Manager config: " + e.Message);
            ShowInfo("ERROR: Failed to write config files.\n" + e.Message);
            yield break;
        }

        // 5) Hyperspace: only installed once ftlman has been used to apply Hyperspace
        if (hyperspace)
        {
            yield return HyperspaceFlow(hyperspaceData);
            yield break;
        }

        ShowInfo("Installation complete!");
    }

    bool HyperspaceFilesDetected()
    {
        return File.Exists(Path.Combine(ftlPath, HyperspaceDllName))
            && File.Exists(Path.Combine(ftlPath, GameDatBackupName))
            && File.Exists(Path.Combine(ftlPath, GameExeBackupName));
    }

    IEnumerator HyperspaceFlow(FileDownloader.FileData hyperspaceData)
    {
        ShowInfo("Opening FTL Manager...");

        if (!LaunchFtlMan())
            yield break;

        ShowInfo("Waiting for Hyperspace to be applied in FTL Manager...");

        float elapsed = 0f;

        // Wait for Hyperspace.dll, ftl.dat.vanilla and FTLGame_orig.exe
        while (!HyperspaceFilesDetected())
        {
            if (elapsed >= HyperspaceWaitTimeoutSeconds)
            {
                ShowInfo("ERROR: Hyperspace was not detected.\nApply Hyperspace in FTL Manager, then run the setup again.");
                yield break;
            }

            elapsed += 1f;
            yield return new WaitForSeconds(1f);
        }

        // Let ftlman finish writing its files
        yield return new WaitForSeconds(3f);

        ShowInfo("Installing Hyperspace...");

        yield return InstallSingleFile(hyperspaceData, HyperspaceDllName, ftlPath);

        if (!lastSingleFileSuccess)
        {
            ShowInfo("ERROR: Hyperspace download failed!");
            yield break;
        }

        ShowInfo("Installation complete!");
    }

    // Launches ftlman.exe as administrator. Returns false (after showing an error) if it could not be started.
    bool LaunchFtlMan()
    {
        string ftlManDir = Path.Combine(ftlPath, FtlManDirName);
        string exePath = Path.Combine(ftlManDir, FtlManExeName);

        try
        {
            if (!File.Exists(exePath))
            {
                UnityEngine.Debug.LogWarning("ftlman.exe not found: " + exePath);
                ShowInfo("ERROR: ftlman.exe was not found (Hyperspace needs FTL Manager):\n" + exePath);
                return false;
            }

            ProcessStartInfo startInfo = new ProcessStartInfo(exePath);
            startInfo.WorkingDirectory = ftlManDir;
            startInfo.UseShellExecute = true;
            startInfo.Verb = "runas"; // run as administrator
            Process.Start(startInfo);

            UnityEngine.Debug.Log("Launched FTL Manager (admin): " + exePath);
            return true;
        }
        catch (System.ComponentModel.Win32Exception e)
        {
            // 1223 = the user cancelled the UAC prompt
            if (e.NativeErrorCode == 1223)
            {
                UnityEngine.Debug.LogWarning("Admin prompt cancelled by the user.");
                ShowInfo("ERROR: FTL Manager was not launched (administrator permission refused).");
            }
            else
            {
                UnityEngine.Debug.LogWarning("Failed to launch FTL Manager: " + e.Message);
                ShowInfo("ERROR: FTL Manager could not be launched.\n" + e.Message);
            }
            return false;
        }
        catch (System.Exception e)
        {
            UnityEngine.Debug.LogWarning("Failed to launch FTL Manager: " + e.Message);
            ShowInfo("ERROR: FTL Manager could not be launched.\n" + e.Message);
            return false;
        }
    }

    string ResolveFileName(FileDownloader.FileData data, string defaultName)
    {
        if (data == null)
            return defaultName;

        if (!string.IsNullOrEmpty(data.fileName))
            return data.fileName;

        if (!string.IsNullOrEmpty(data.url))
            return GetFileNameFromUrl(data.url, defaultName);

        return defaultName;
    }

    IEnumerator InstallSingleFile(FileDownloader.FileData data, string defaultName, string targetDir, string forcedFileName = null)
    {
        lastSingleFileSuccess = false;

        if (data == null || string.IsNullOrEmpty(data.url))
        {
            UnityEngine.Debug.LogError("URL not set for " + defaultName);
            yield break;
        }

        string fileName = !string.IsNullOrEmpty(forcedFileName) ? forcedFileName : ResolveFileName(data, defaultName);

        string tempDir = Path.Combine(Application.persistentDataPath, "FTLSingleTemp");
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

    string GetFileNameFromUrl(string url, string fallback)
    {
        try
        {
            string name = url.Substring(url.LastIndexOf('/') + 1);

            if (name.Contains("?"))
                name = name.Substring(0, name.IndexOf("?"));

            if (!string.IsNullOrEmpty(name))
                return name;
        }
        catch { }

        return fallback;
    }

    // =====================================================================
    // FTL MANAGER CONFIG FILES
    // =====================================================================

    string EscapeJsonString(string value)
    {
        return value.Replace("\\", "\\\\").Replace("\"", "\\\"");
    }

    string BuildSettingsJson(string gameDir)
    {
        return "{\"mod_directory\":\"mods\",\"ftl_directory\":\"" + EscapeJsonString(gameDir) +
               "\",\"dirs_are_mods\":true,\"zips_are_mods\":true,\"ftl_is_zip\":true,\"repack_ftl_data\":true," +
               "\"disable_hs_installer\":false,\"autoupdate\":true,\"warn_about_missing_hyperspace\":true," +
               "\"theme\":{\"colors\":\"Dark\",\"opacity\":1.0}}";
    }

    void WriteSettingsJson()
    {
        string ftlManDir = Path.Combine(ftlPath, FtlManDirName);
        Directory.CreateDirectory(ftlManDir);

        string settingsPath = Path.Combine(ftlManDir, "settings.json");
        string escapedPath = EscapeJsonString(ftlPath);
        string newField = "\"ftl_directory\":\"" + escapedPath + "\"";

        if (File.Exists(settingsPath))
        {
            string text = File.ReadAllText(settingsPath);

            Regex fieldRegex = new Regex("\"ftl_directory\"\\s*:\\s*\"(?:[^\"\\\\]|\\\\.)*\"");

            if (fieldRegex.IsMatch(text))
            {
                text = fieldRegex.Replace(text, m => newField, 1);
                File.WriteAllText(settingsPath, text);
                UnityEngine.Debug.Log("Updated ftl_directory in existing settings.json");
                return;
            }

            // Field missing: insert it right after the first '{'
            int braceIndex = text.IndexOf('{');
            if (braceIndex >= 0)
            {
                bool emptyObject = Regex.IsMatch(text.Substring(braceIndex + 1), @"^\s*\}");
                text = text.Insert(braceIndex + 1, newField + (emptyObject ? "" : ","));
                File.WriteAllText(settingsPath, text);
                UnityEngine.Debug.Log("Added ftl_directory to existing settings.json");
                return;
            }
        }

        File.WriteAllText(settingsPath, BuildSettingsJson(ftlPath));
        UnityEngine.Debug.Log("settings.json created: " + settingsPath);
    }

    string BuildModOrderEntries(List<string> modFiles)
    {
        List<string> entries = new List<string>();

        foreach (string modFile in modFiles)
            entries.Add("{\"filename\":\"" + EscapeJsonString(modFile) + "\",\"enabled\":true}");

        return string.Join(",", entries.ToArray());
    }

    void WriteModOrderJson(List<string> modFiles, bool enforceFirst)
    {
        if (modFiles == null || modFiles.Count == 0)
            return;

        string modsDir = Path.Combine(ftlPath, FtlManDirName, "mods");
        Directory.CreateDirectory(modsDir);

        string modOrderPath = Path.Combine(modsDir, "modorder.json");

        if (File.Exists(modOrderPath))
        {
            string text = File.ReadAllText(modOrderPath);

            if (enforceFirst)
            {
                // MV: remove any existing entry of these mods, then put them first in the exact given order.
                // Other mods are kept untouched, after them.
                foreach (string modFile in modFiles)
                {
                    text = Regex.Replace(
                        text,
                        "\\{[^{}]*\"filename\"\\s*:\\s*\"" + Regex.Escape(EscapeJsonString(modFile)) + "\"[^{}]*\\}",
                        "");
                }

                // Clean up the commas left by the removals
                text = Regex.Replace(text, @",\s*,", ",");
                text = Regex.Replace(text, @"\[\s*,", "[");
                text = Regex.Replace(text, @",\s*\]", "]");
            }
            else
            {
                // Vanilla: only add the mods that are not already listed
                List<string> missing = new List<string>();
                foreach (string modFile in modFiles)
                {
                    if (!text.Contains("\"" + EscapeJsonString(modFile) + "\""))
                        missing.Add(modFile);
                }

                if (missing.Count == 0)
                {
                    UnityEngine.Debug.Log("modorder.json already contains all mods");
                    return;
                }

                modFiles = missing;
            }

            Match m = new Regex("\"order\"\\s*:\\s*\\[").Match(text);

            if (m.Success)
            {
                int insertAt = m.Index + m.Length;
                bool emptyArray = Regex.IsMatch(text.Substring(insertAt), @"^\s*\]");

                text = text.Insert(insertAt, BuildModOrderEntries(modFiles) + (emptyArray ? "" : ","));
                File.WriteAllText(modOrderPath, text);
                UnityEngine.Debug.Log("Updated modorder.json (mods placed first)");
                return;
            }
        }

        string defaultJson = "{\"hyperspace\":null,\"order\":[" + BuildModOrderEntries(modFiles) + "]}";
        File.WriteAllText(modOrderPath, defaultJson);
        UnityEngine.Debug.Log("modorder.json created: " + modOrderPath);
    }

    // File names of every mod this tool can install in ftlman\mods (vanilla + MV)
    HashSet<string> GetManagedModFileNames()
    {
        HashSet<string> names = new HashSet<string>();

        names.Add(ApModFileName);
        names.Add(ResolveFileName(ftlAP, ApModFileName));
        names.Add(MvApModFileName);
        names.Add(ResolveFileName(ftlmvData, "ftlmv_data.zip"));
        names.Add(ResolveFileName(ftlmvAssets, "ftlmv_assets.zip"));

        return names;
    }

    // =====================================================================
    // REVERT
    // =====================================================================

    private void ExecuteRevert()
    {
        ftlPath = GetFTLPath();

        if (string.IsNullOrEmpty(ftlPath))
        {
            string platform = isEpic ? "Epic" : "Steam";
            ShowInfo("Game not found on " + platform + ". Please check your installation.");
            return;
        }

        bool clearAP = clearAPModsToggle != null && clearAPModsToggle.isOn;
        bool fullClear = fullClearToggle != null && fullClearToggle.isOn;

        if (!clearAP && !fullClear)
        {
            ShowInfo("Please select at least one revert option.");
            return;
        }

        if (clearAP)
        {
            CleanupProcesses();

            ShowInfo("Removing AP mods...");

            string modsDir = Path.Combine(ftlPath, FtlManDirName, "mods");
            foreach (string modFile in GetManagedModFileNames())
                SafeDeleteFileSync(Path.Combine(modsDir, modFile));

            DeleteOldVersionFiles();

            ShowInfo("AP mods removed successfully!");
            return;
        }

        bool hasOtherMods = HasOtherMods(Path.Combine(ftlPath, FtlManDirName, "mods"));

        if (fullClear &&
            hasOtherMods &&
            !pendingFullClearConfirmation)
        {
            pendingFullClearConfirmation = true;

            ShowConfirmation(
                "Other mods were detected.\nDo you REALLY want to fully clear FTL?",
                "ForceFullClear"
            );
            return;
        }

        pendingFullClearConfirmation = false;

        CleanupProcesses();

        if (fullClear)
            StartCoroutine(FullClearRoutine());
    }

    IEnumerator FullClearRoutine()
    {
        ShowInfo("Clearing FTL...");

        // FTLGame.exe and ftl.dat are handled below: they are only replaced
        // if ftlman created FTLGame_orig.exe / ftl.dat.vanilla.
        string[] filesToDelete = new string[]
        {
            "FTL_HS.log",
            "zhl.log",
            "settings.ini",
            "FTL_HS.log.bak",
            "zhl.log.bak",
            "xinput1_4.dll",
            HyperspaceDllName
        };

        foreach (string file in filesToDelete)
            yield return DeleteFileForce(Path.Combine(ftlPath, file));

        SafeDeleteDirectory(Path.Combine(ftlPath, FtlManDirName));
        DeleteOldVersionFiles();

        // If FTLGame_orig.exe and/or ftl.dat.vanilla exist (created by ftlman), delete the patched
        // FTLGame.exe and/or ftl.dat and give the originals their real name back.
        try
        {
            RestoreFile(Path.Combine(ftlPath, GameExeBackupName), Path.Combine(ftlPath, GameExeName));
            RestoreFile(Path.Combine(ftlPath, GameDatBackupName), Path.Combine(ftlPath, GameDatName));
        }
        catch (System.Exception e)
        {
            UnityEngine.Debug.LogError("Failed to restore original files: " + e.Message);
        }

        if (!isEpic)
        {
            // Ask Steam to verify the game files
            try
            {
                ProcessStartInfo startInfo = new ProcessStartInfo("steam://validate/" + SteamAppId);
                startInfo.UseShellExecute = true;
                Process.Start(startInfo);
            }
            catch (System.Exception e)
            {
                UnityEngine.Debug.LogWarning("Failed to start Steam validation: " + e.Message);
            }

            ShowInfo("Full clear completed!");
        }
        else
        {
            // Epic has no URI to trigger file verification
            ShowInfo("Full clear completed!\nPlease verify the game files in the Epic Games Launcher.");
        }
    }

    void RestoreFile(string backup, string original)
    {
        if (!File.Exists(backup))
        {
            UnityEngine.Debug.Log("No legacy backup to restore: " + backup);
            return;
        }

        if (File.Exists(original))
        {
            File.SetAttributes(original, FileAttributes.Normal);
            File.Delete(original);
        }

        File.Move(backup, original);
        UnityEngine.Debug.Log("Restored " + backup + " -> " + original);
    }

    bool HasOtherMods(string modsPath)
    {
        if (!Directory.Exists(modsPath))
            return false;

        if (Directory.GetDirectories(modsPath).Length > 0)
            return true;

        HashSet<string> managed = GetManagedModFileNames();

        foreach (string file in Directory.GetFiles(modsPath))
        {
            string fileName = Path.GetFileName(file);

            if (managed.Contains(fileName) || fileName == "modorder.json")
                continue;

            return true;
        }

        return false;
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
    // APWORLD
    // =====================================================================

    IEnumerator InstallAPWorld()
    {
        lastApWorldInstallSuccess = false;

        while (!configLoaded)
        {
            UnityEngine.Debug.Log("Waiting for config to load...");
            yield return new WaitForSeconds(0.5f);
        }

        bool mv = IsMV;
        FileDownloader.FileData apworldData = mv ? ftlmvApworld : ftlApworld;
        string defaultApworldName = mv ? "ftl_mv.apworld" : "ftl.apworld";

        UnityEngine.Debug.Log("Config loaded. APWorld URL: " + apworldData.url);

        if (string.IsNullOrEmpty(apworldData.url))
        {
            ShowInfo("ERROR: APWorld URL is empty!");
            UnityEngine.Debug.LogError("APWorld URL not set!");
            yield break;
        }

        string fileName = ResolveFileName(apworldData, defaultApworldName);

        string localPath = Path.Combine(Application.persistentDataPath, fileName);

        UnityEngine.Debug.Log("Downloading APWorld from: " + apworldData.url);
        UnityEngine.Debug.Log("Saving to: " + localPath);

        yield return DownloadFile(apworldData.url, localPath);

        if (!File.Exists(localPath))
        {
            UnityEngine.Debug.LogError("Download failed: file not found at " + localPath);
            ShowInfo("ERROR: APWorld download failed!");
            yield break;
        }

        UnityEngine.Debug.Log("File downloaded successfully: " + localPath);

        string customWorldsDir = GetApCustomWorldsPath();

        if (string.IsNullOrEmpty(customWorldsDir))
        {
            ShowInfo("Archipelago directory not found. Please report it on the Discord server.");
            UnityEngine.Debug.LogError("No existing custom_worlds folder found, installation cancelled.");
            DeleteTempFile(localPath);
            yield break;
        }

        string target = Path.Combine(customWorldsDir, fileName);
        UnityEngine.Debug.Log("Using target path: " + target);

        if (File.Exists(target))
        {
            try
            {
                File.Delete(target);
                UnityEngine.Debug.Log("Deleted old apworld file");
            }
            catch { }
        }

        try
        {
            File.Copy(localPath, target, true);

            UnityEngine.Debug.Log("APWorld file copied to: " + target);

            ShowInfo("APWorld installed successfully!");
            lastApWorldInstallSuccess = true;
        }
        catch (System.Exception e)
        {
            UnityEngine.Debug.LogError("Failed to copy APWorld: " + e.Message);
            ShowInfo("ERROR: Failed to install APWorld\n" + e.Message);
            DeleteTempFile(localPath);
            yield break;
        }

        DeleteTempFile(localPath);
    }

    void DeleteTempFile(string localPath)
    {
        try
        {
            if (File.Exists(localPath))
            {
                File.Delete(localPath);
                UnityEngine.Debug.Log("Cleaned up temporary file: " + localPath);
            }
        }
        catch (System.Exception e)
        {
            UnityEngine.Debug.LogWarning("Could not delete temporary file: " + e.Message);
        }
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
    // PROCESSES
    // =====================================================================

    void CleanupProcesses()
    {
        try
        {
            foreach (Process p in Process.GetProcessesByName("FTLGame"))
            {
                try { p.Kill(); } catch { }
            }
        }
        catch { }

        // ftlman can lock files in its own folder
        try
        {
            foreach (Process p in Process.GetProcessesByName("ftlman"))
            {
                try { p.Kill(); } catch { }
            }
        }
        catch { }
    }

    // =====================================================================
    // FILE HELPERS
    // =====================================================================

    void SafeDeleteFileSync(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.SetAttributes(path, FileAttributes.Normal);
                File.Delete(path);
            }
        }
        catch { }
    }

    IEnumerator DeleteFileForce(string path)
    {
        float timer = 0f;

        while (File.Exists(path) && timer < 6f)
        {
            try
            {
                File.SetAttributes(path, FileAttributes.Normal);
                File.Delete(path);

                if (!File.Exists(path))
                    yield break;
            }
            catch { }

            timer += 0.5f;
            yield return new WaitForSeconds(0.5f);
        }
    }

    void SafeDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, true);
        }
        catch { }
    }

    void MoveDirectory(string source, string target)
    {
        if (!Directory.Exists(source))
            return;

        Directory.CreateDirectory(target);

        foreach (string dir in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(dir.Replace(source, target));

        foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            string dest = file.Replace(source, target);

            Directory.CreateDirectory(Path.GetDirectoryName(dest));

            if (File.Exists(dest))
                File.Delete(dest);

            File.Move(file, dest);
        }

        try
        {
            Directory.Delete(source, true);
        }
        catch { }
    }

    // =====================================================================
    // VERSION FILES (game root only)
    // =====================================================================

    void CreateVersionFile(string apUrl, bool mv)
    {
        try
        {
            string apVersion = ExtractVersionFromUrl(apUrl, @"/releases/download/([^/]+)/");

            string versionFileName = "FTL AP Version " + apVersion + ".txt";
            string content = "FTL AP Setup Tool\n";
            content += "https://github.com/quackexclamationmark/Archipelago-Setup-Tool\n";
            content += "\n";
            content += mv ? "=== AP MOD (MV) ===\n" : "=== AP MOD ===\n";
            content += "Downloaded from: " + apUrl + "\n";
            content += "Version: " + apVersion + "\n";
            content += "\n";
            content += "Downloaded at: " + System.DateTime.Now + "\n";

            DeleteOldVersionFiles();

            string rootVersionPath = Path.Combine(ftlPath, versionFileName);
            File.WriteAllText(rootVersionPath, content);
            UnityEngine.Debug.Log("Version file created in root: " + rootVersionPath);
        }
        catch (System.Exception e)
        {
            UnityEngine.Debug.LogError("Error creating version file: " + e.Message);
        }
    }

    void DeleteOldVersionFiles()
    {
        try
        {
            Regex pattern = new Regex(@"FTL AP Version .+\.txt");

            if (string.IsNullOrEmpty(ftlPath) || !Directory.Exists(ftlPath))
                return;

            foreach (string file in Directory.GetFiles(ftlPath))
            {
                string fileName = Path.GetFileName(file);

                if (!pattern.IsMatch(fileName))
                    continue;

                try
                {
                    File.Delete(file);
                    UnityEngine.Debug.Log("Deleted old version file: " + fileName);
                }
                catch (System.Exception e)
                {
                    UnityEngine.Debug.LogWarning("Could not delete old version file: " + e.Message);
                }
            }
        }
        catch (System.Exception e)
        {
            UnityEngine.Debug.LogError("Error cleaning up old version files: " + e.Message);
        }
    }

    string ExtractVersionFromUrl(string url, string pattern)
    {
        try
        {
            Regex regex = new Regex(pattern);
            Match match = regex.Match(url);

            if (match.Success)
                return match.Groups[1].Value;
        }
        catch { }

        if (!string.IsNullOrEmpty(url))
        {
            int idx = url.LastIndexOf('/');
            if (idx >= 0 && idx + 1 < url.Length)
                return url.Substring(idx + 1);
        }

        return "Unknown";
    }

    // =====================================================================
    // PATHS / REMOTE CONFIG
    // =====================================================================

    string GetFTLPath()
    {
        return isEpic ? GetFTLEpicPath() : GetFTLSteamPath();
    }

    string GetFTLSteamPath()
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
                System.IO.DriveInfo[] drives = System.IO.DriveInfo.GetDrives();

                foreach (System.IO.DriveInfo drive in drives)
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

    string GetFTLEpicPath()
    {
        string[] quickPaths = new string[]
        {
            Path.Combine(@"C:\Program Files\Epic Games", epicGameFolderName),
            Path.Combine(@"C:\Games\Epic", epicGameFolderName),
        };

        foreach (string path in quickPaths)
        {
            try
            {
                if (Directory.Exists(path))
                {
                    UnityEngine.Debug.Log("Found Game (Epic) at: " + path);
                    return path;
                }
            }
            catch { }
        }

        // Epic Games Launcher manifests
        try
        {
            string epicBaseDir = Path.Combine(
                System.Environment.GetFolderPath(System.Environment.SpecialFolder.CommonApplicationData),
                "Epic", "EpicGamesLauncher", "Data", "Manifests"
            );

            if (Directory.Exists(epicBaseDir))
            {
                foreach (string manifest in Directory.GetFiles(epicBaseDir, "*.item"))
                {
                    try
                    {
                        string content = File.ReadAllText(manifest);

                        if (!content.Contains(epicGameFolderName))
                            continue;

                        Match match = Regex.Match(content, "\"InstallLocation\"\\s*:\\s*\"([^\"]+)\"");

                        if (match.Success)
                        {
                            string epicPath = match.Groups[1].Value.Replace("\\\\", "\\");

                            if (Directory.Exists(epicPath))
                            {
                                UnityEngine.Debug.Log("Found Game (Epic) at: " + epicPath);
                                return epicPath;
                            }
                        }
                    }
                    catch { }
                }
            }
        }
        catch { }

        if (remoteConfig != null && remoteConfig.epicSearchPaths != null)
        {
            try
            {
                System.IO.DriveInfo[] drives = System.IO.DriveInfo.GetDrives();

                foreach (System.IO.DriveInfo drive in drives)
                {
                    if (drive.DriveType != System.IO.DriveType.Fixed)
                        continue;

                    foreach (string relativePath in remoteConfig.epicSearchPaths)
                    {
                        if (string.IsNullOrEmpty(relativePath))
                            continue;

                        try
                        {
                            string epicPath = Path.Combine(drive.Name, relativePath, epicGameFolderName);
                            if (Directory.Exists(epicPath))
                            {
                                UnityEngine.Debug.Log("Found Game (Epic, via remote config) at: " + epicPath);
                                return epicPath;
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        UnityEngine.Debug.LogWarning("Game (Epic) not found.");
        return "";
    }

    IEnumerator LoadRemoteConfig()
    {
        string url = "https://raw.githubusercontent.com/quackexclamationmark/Archipelago-Setup-Tool/refs/heads/main/RemoteConfig/config.json";

        UnityEngine.Networking.UnityWebRequest request = UnityEngine.Networking.UnityWebRequest.Get(url);
        yield return request.SendWebRequest();

        if (request.result != UnityEngine.Networking.UnityWebRequest.Result.Success)
        {
            UnityEngine.Debug.LogWarning("Config load failed (this is OK, config is optional): " + request.error);
            ApplyFTLConfig(); // still applies the MV default URLs
            configLoaded = true;
            yield break;
        }

        try
        {
            remoteConfig = JsonUtility.FromJson<FTLConfig>(request.downloadHandler.text);
            UnityEngine.Debug.Log("Remote config loaded successfully");
        }
        catch (System.Exception e)
        {
            UnityEngine.Debug.LogWarning("Config parsing failed (this is OK, config is optional): " + e.Message);
        }

        ApplyFTLConfig();

        configLoaded = true;

        ftlPath = GetFTLPath();
        UpdatePlatformStatus();
    }

    string GetApCustomWorldsPath()
    {
        if (remoteConfig != null && remoteConfig.apSearchPaths != null)
        {
            try
            {
                System.IO.DriveInfo[] drives = System.IO.DriveInfo.GetDrives();

                foreach (System.IO.DriveInfo drive in drives)
                {
                    if (drive.DriveType != System.IO.DriveType.Fixed)
                        continue;

                    foreach (string relativePath in remoteConfig.apSearchPaths)
                    {
                        if (string.IsNullOrEmpty(relativePath))
                            continue;

                        try
                        {
                            string path = Path.Combine(drive.Name, relativePath, "custom_worlds");
                            if (Directory.Exists(path))
                            {
                                UnityEngine.Debug.Log("Found Archipelago custom_worlds (via remote config) at: " + path);
                                return path;
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        UnityEngine.Debug.LogWarning("Archipelago custom_worlds directory not found.");
        return "";
    }
}