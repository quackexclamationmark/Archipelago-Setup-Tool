using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SADXManualDL : MonoBehaviour
{
    public FileDownloader downloader;

    [Header("SADX FILES")]
    public FileDownloader.FileData sadxApworld;
    public FileDownloader.FileData sadxAP;
    public FileDownloader.FileData sadxModInstaller;

    [Header("GAME FOLDER NAME")]
    public string steamGameFolderName = "Sonic Adventure DX";

    [Header("FEATURE TOGGLES")]
    public Toggle installAPWorldToggle;
    public Toggle installAPModToggle;
    public Toggle installModInstallerToggle;

    [Header("CONFIRMATION PANEL")]
    public GameObject confirmationPanel;
    public TextMeshProUGUI confirmationMessage;
    public Button confirmButton;
    public Button cancelButton;

    [Header("INFO PANEL")]
    public GameObject infoPanel;
    public TextMeshProUGUI infoText;
    public Button infoOkButton;

    private const string ModInstallerFileName = "sadx_setup.exe";
    private const string ModManagerExeName = "SAModManager.exe";
    private const string ModsDirName = "mods";
    private const string ApWorldDefaultName = "sadx.apworld";

    private const string ModInstallerInstructions =
        "The game's downpatcher will open. After selecting the game's install location, pick 'Preset mode' and for preset, chose Steam to 2004. When you're done, close the installer.";

    private string gamePath;
    private string pendingAction;
    private SADXConfig remoteConfig;
    private bool configLoaded = false;
    private bool lastApWorldInstallSuccess = false;
    private bool lastDownloadSuccess = false;
    private bool lastSingleFileSuccess = false;
    private bool lastZipInstallSuccess = false;

    private float infoDefaultFontSize = 36f;
    private bool infoDefaultAutoSizing = false;
    private TextMeshProUGUI okButtonText;
    private string okDefaultLabel = "OK";

    [System.Serializable]
    public class SADXConfig
    {
        public string sadxApworld;
        public string sadxAP;
        public string sadxModInstaller;

        public string[] steamSearchPaths;
        public string[] apSearchPaths;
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

        if (installAPWorldToggle != null)
            installAPWorldToggle.isOn = true;

        if (installAPModToggle != null)
            installAPModToggle.isOn = true;

        if (installModInstallerToggle != null)
            installModInstallerToggle.isOn = true;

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

    void SetUrlIfNotEmpty(FileDownloader.FileData data, string url)
    {
        if (data != null && !string.IsNullOrEmpty(url))
            data.url = url;
    }

    void ApplyConfig()
    {
        if (remoteConfig == null)
            return;

        SetUrlIfNotEmpty(sadxApworld, remoteConfig.sadxApworld);
        SetUrlIfNotEmpty(sadxAP, remoteConfig.sadxAP);
        SetUrlIfNotEmpty(sadxModInstaller, remoteConfig.sadxModInstaller);
    }

    // =====================================================================
    // CONFIRMATION
    // =====================================================================

    public void RunSetup()
    {
        ShowConfirmation("Are you sure you want to setup?", "Setup");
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

        bool apworld = installAPWorldToggle != null && installAPWorldToggle.isOn;
        bool apmod = installAPModToggle != null && installAPModToggle.isOn;
        bool installer = installModInstallerToggle != null && installModInstallerToggle.isOn;

        bool needsGamePath = apmod || installer;

        if (!needsGamePath && !apworld)
        {
            ShowInfo("Please select at least one component to install.");
            return;
        }

        if (needsGamePath && (string.IsNullOrEmpty(gamePath) || !Directory.Exists(gamePath)))
        {
            ShowInfo("Game not found on Steam. Please check your installation.");
            return;
        }

        StartCoroutine(SetupRoutine(apworld, apmod, installer));
    }

    IEnumerator SetupRoutine(bool apworld, bool apmod, bool installer)
    {
        // The downpatcher instructions are shown right after the user confirmed
        if (installer)
            yield return ModInstallerInstructionsCountdown();

        yield return InstallFlow(apworld, apmod, installer);
    }

    // Shows the instructions with a countdown on the OK button (not clickable during it),
    // then waits for the user to press OK.
    IEnumerator ModInstallerInstructionsCountdown()
    {
        if (infoPanel == null || infoText == null)
            yield break;

        ShowInfo(ModInstallerInstructions);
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

    IEnumerator InstallFlow(bool apworld, bool apmod, bool installer)
    {
        while (!configLoaded)
            yield return null;

        CleanupProcesses();

        // 1) Mod installer (sadx_setup.exe): download into the game folder, run it, wait for it to be closed
        if (installer)
        {
            ShowInfo("Downloading the mod installer...");

            yield return InstallSingleFile(sadxModInstaller, ModInstallerFileName, gamePath, ModInstallerFileName);

            if (!lastSingleFileSuccess)
            {
                ShowInfo("ERROR: Mod installer download failed!");
                yield break;
            }

            ShowInfo("Waiting for the installer to be closed...");

            Process installerProcess = LaunchProcess(Path.Combine(gamePath, ModInstallerFileName), gamePath, true);

            if (installerProcess == null)
                yield break;

            while (!HasExitedSafe(installerProcess))
                yield return new WaitForSeconds(0.5f);

            UnityEngine.Debug.Log("sadx_setup.exe closed");
        }

        // 2) AP mod (zip -> content goes into <game>\mods)
        if (apmod)
        {
            ShowInfo("Installing AP mod...");

            yield return InstallApModZip();

            if (!lastZipInstallSuccess)
                yield break;
        }

        // 3) APWorld
        if (apworld)
        {
            ShowInfo("Installing APWorld...");
            yield return InstallAPWorld();

            if (!lastApWorldInstallSuccess)
                yield break;
        }

        // 4) Open SAModManager once the installer has been closed
        if (installer)
        {
            string managerPath = Path.Combine(gamePath, ModManagerExeName);

            if (!File.Exists(managerPath))
            {
                ShowInfo("Installation complete, but " + ModManagerExeName + " was not found:\n" + managerPath);
                yield break;
            }

            LaunchProcess(managerPath, gamePath, false);
        }

        ShowInfo("Installation complete!");
    }

    IEnumerator InstallApModZip()
    {
        lastZipInstallSuccess = false;

        if (sadxAP == null || string.IsNullOrEmpty(sadxAP.url))
        {
            ShowInfo("ERROR: AP mod URL is empty!");
            yield break;
        }

        string extractPath = Path.Combine(Application.persistentDataPath, "SADXAPTemp");
        SafeDeleteDirectory(extractPath);

        yield return downloader.DownloadAndExtract(sadxAP, Application.persistentDataPath, extractPath);

        if (!Directory.Exists(extractPath))
        {
            ShowInfo("ERROR: AP mod download failed!");
            yield break;
        }

        try
        {
            string modsDir = Path.Combine(gamePath, ModsDirName);
            Directory.CreateDirectory(modsDir); // created if it does not exist

            // The content of the zip goes directly into the mods folder
            MoveDirectory(extractPath, modsDir);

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

    // =====================================================================
    // PROCESSES
    // =====================================================================

    // Starts an executable. Returns null (after showing an error) if it could not be started.
    Process LaunchProcess(string exePath, string workingDir, bool asAdmin)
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

            if (asAdmin)
                startInfo.Verb = "runas";

            Process p = Process.Start(startInfo);
            UnityEngine.Debug.Log("Launched: " + exePath);
            return p;
        }
        catch (System.ComponentModel.Win32Exception e)
        {
            // 1223 = the user cancelled the UAC prompt
            if (e.NativeErrorCode == 1223)
                ShowInfo("ERROR: " + Path.GetFileName(exePath) + " was not launched (administrator permission refused).");
            else
                ShowInfo("ERROR: " + Path.GetFileName(exePath) + " could not be launched.\n" + e.Message);
            return null;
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
        string[] names = new string[] { "sadx_setup", "SAModManager" };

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

    IEnumerator InstallSingleFile(FileDownloader.FileData data, string defaultName, string targetDir, string forcedFileName = null)
    {
        lastSingleFileSuccess = false;

        if (data == null || string.IsNullOrEmpty(data.url))
        {
            UnityEngine.Debug.LogError("URL not set for " + defaultName);
            yield break;
        }

        string fileName = !string.IsNullOrEmpty(forcedFileName) ? forcedFileName : ResolveFileName(data, defaultName);

        string tempDir = Path.Combine(Application.persistentDataPath, "SADXSingleTemp");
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
            yield return new WaitForSeconds(0.5f);

        if (sadxApworld == null || string.IsNullOrEmpty(sadxApworld.url))
        {
            ShowInfo("ERROR: APWorld URL is empty!");
            yield break;
        }

        string fileName = ResolveFileName(sadxApworld, ApWorldDefaultName);
        string localPath = Path.Combine(Application.persistentDataPath, fileName);

        yield return DownloadFile(sadxApworld.url, localPath);

        if (!lastDownloadSuccess || !File.Exists(localPath))
        {
            ShowInfo("ERROR: APWorld download failed!");
            yield break;
        }

        string customWorldsDir = GetApCustomWorldsPath();

        if (string.IsNullOrEmpty(customWorldsDir))
        {
            ShowInfo("Archipelago directory not found. Please report it on the Discord server.");
            DeleteTempFile(localPath);
            yield break;
        }

        string target = Path.Combine(customWorldsDir, fileName);

        try
        {
            if (File.Exists(target))
                File.Delete(target);

            File.Copy(localPath, target, true);
            UnityEngine.Debug.Log("APWorld file copied to: " + target);
            lastApWorldInstallSuccess = true;
        }
        catch (System.Exception e)
        {
            UnityEngine.Debug.LogError("Failed to copy APWorld: " + e.Message);
            ShowInfo("ERROR: Failed to install APWorld\n" + e.Message);
        }

        DeleteTempFile(localPath);
    }

    void DeleteTempFile(string localPath)
    {
        try
        {
            if (File.Exists(localPath))
                File.Delete(localPath);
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
    // PATHS / REMOTE CONFIG
    // =====================================================================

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
            remoteConfig = JsonUtility.FromJson<SADXConfig>(request.downloadHandler.text);
            UnityEngine.Debug.Log("Remote config loaded successfully");
        }
        catch (System.Exception e)
        {
            UnityEngine.Debug.LogWarning("Config parsing failed: " + e.Message);
        }

        ApplyConfig();

        configLoaded = true;
    }

    string GetApCustomWorldsPath()
    {
        if (remoteConfig != null && remoteConfig.apSearchPaths != null)
        {
            try
            {
                foreach (System.IO.DriveInfo drive in System.IO.DriveInfo.GetDrives())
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