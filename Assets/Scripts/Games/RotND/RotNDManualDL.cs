using Microsoft.Win32;
using System.Collections;
using System.Diagnostics;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class RotNDManualDL : MonoBehaviour
{
    public FileDownloader downloader;

    [Header("ROTND FILES")]
    public FileDownloader.FileData apworld;
    public FileDownloader.FileData apMod;
    public FileDownloader.FileData bepInEx;
    public FileDownloader.FileData rotndMan;

    [Header("GAME FOLDER NAMES")]
    public string steamGameFolderName = "RiftOfTheNecroDancerOSTVolume1";

    [Header("FEATURE TOGGLES")]
    public Toggle installAPWorldToggle;
    public Toggle installAPModToggle;
    public Toggle installBepInExToggle;
    public Toggle installManagerToggle;

    [Header("LAUNCH OPTIONS")]
    public Toggle secondLaunchToggle;

    [Header("REVERT OPTIONS")]
    public Toggle fullCleanBepInExToggle;
    public Toggle removeAPModsOnlyToggle;

    [Header("CONFIRMATION PANEL")]
    public GameObject confirmationPanel;
    public TextMeshProUGUI confirmationMessage;
    public Button confirmButton;
    public Button cancelButton;

    [Header("INFO PANEL")]
    public GameObject infoPanel;
    public TextMeshProUGUI infoText;
    public Button infoOkButton;

    private const string ManagerFileName = "RiftOfTheNecroManager.dll";
    private const string APModFolderPrefKey = "APModFolderName";

    private string rotNDPath;
    private string pendingAction;
    private bool pendingFullCleanConfirmation = false;
    private RotNDConfig remoteConfig;
    private bool configLoaded = false;
    private bool lastApWorldInstallSuccess = false;

    [System.Serializable]
    public class RotNDConfig
    {
        public string rotndAP;
        public string rotndApworld;
        public string rotndBepInEx;
        public string rotndMan;
        public string[] steamSearchPaths;
        public string[] apSearchPaths;
    }

    void Start()
    {
        rotNDPath = GetRotNDPath();
        StartCoroutine(LoadRemoteConfig());

        if (infoPanel != null)
            infoPanel.SetActive(false);

        if (infoOkButton != null)
            infoOkButton.onClick.AddListener(CloseInfoPanel);

        if (secondLaunchToggle != null)
            secondLaunchToggle.isOn = false;

        if (confirmationPanel != null)
            confirmationPanel.SetActive(false);

        if (confirmButton != null)
            confirmButton.onClick.AddListener(OnConfirm);

        if (cancelButton != null)
            cancelButton.onClick.AddListener(OnCancel);

        if (removeAPModsOnlyToggle != null)
            removeAPModsOnlyToggle.isOn = true;

        if (fullCleanBepInExToggle != null)
            fullCleanBepInExToggle.isOn = false;

        if (fullCleanBepInExToggle != null)
            fullCleanBepInExToggle.onValueChanged.AddListener(OnFullCleanChanged);
    }

    void ApplyRotNDConfig()
    {
        if (remoteConfig == null)
            return;

        apMod.url = remoteConfig.rotndAP;
        apworld.url = remoteConfig.rotndApworld;
        bepInEx.url = remoteConfig.rotndBepInEx;
        rotndMan.url = remoteConfig.rotndMan;
    }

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
        confirmationMessage.text = message;
        confirmationPanel.SetActive(true);
    }

    private void OnConfirm()
    {
        confirmationPanel.SetActive(false);

        if (string.IsNullOrEmpty(pendingAction))
            return;

        switch (pendingAction)
        {
            case "Setup":
                ExecuteSetup();
                break;

            case "Revert":
                ExecuteRevert();
                break;

            case "ForceFullClean":
                ExecuteRevert();
                break;
        }
    }

    private void OnCancel()
    {
        confirmationPanel.SetActive(false);
        pendingFullCleanConfirmation = false;
        pendingAction = "";
    }

    private void ExecuteSetup()
    {
        rotNDPath = GetRotNDPath();

        bool apworld = installAPWorldToggle == null || installAPWorldToggle.isOn;
        bool bep = installBepInExToggle != null && installBepInExToggle.isOn;
        bool apmod = installAPModToggle != null && installAPModToggle.isOn;
        bool man = installManagerToggle != null && installManagerToggle.isOn;
        bool needsGamePath = apmod || bep || man;

        if (needsGamePath && (string.IsNullOrEmpty(rotNDPath) || !Directory.Exists(rotNDPath)))
        {
            ShowInfo("Game path not found. Please check your installation.");
            return;
        }

        int count =
            (apworld ? 1 : 0) +
            (bep ? 1 : 0) +
            (apmod ? 1 : 0) +
            (man ? 1 : 0);

        if (apworld && count == 1)
        {
            StartCoroutine(APWorldOnlyFlow());
            return;
        }

        if (bep && count == 1)
        {
            StartCoroutine(BepInExOnlyFlow());
            return;
        }

        if (apmod && count == 1)
        {
            StartCoroutine(APModOnlyFlow());
            return;
        }

        if (man && count == 1)
        {
            StartCoroutine(ManagerOnlyFlow());
            return;
        }

        StartCoroutine(InstallFlow());
    }

    IEnumerator APWorldOnlyFlow()
    {
        yield return new WaitUntil(() => configLoaded);

        ShowInfo("Installing APWorld...");
        yield return new WaitForSeconds(1f);

        yield return InstallAPWorld();

        if (!lastApWorldInstallSuccess)
            yield break;

        if (secondLaunchToggle == null || secondLaunchToggle.isOn)
        {
            LaunchGame();
            yield return new WaitForSeconds(2f);
        }

        ShowInfo("Installation complete!");
    }

    private void ExecuteRevert()
    {
        rotNDPath = GetRotNDPath();

        if (string.IsNullOrEmpty(rotNDPath))
            return;

        string bepinexPath = Path.Combine(rotNDPath, "BepInEx");

        bool removeAP = removeAPModsOnlyToggle != null && removeAPModsOnlyToggle.isOn;
        bool fullClean = fullCleanBepInExToggle != null && fullCleanBepInExToggle.isOn;

        if (!removeAP && !fullClean)
        {
            ShowInfo("Please select at least one revert option.");
            return;
        }

        if (removeAP)
        {
            string pluginsPath = Path.Combine(bepinexPath, "plugins");

            if (!Directory.Exists(pluginsPath))
            {
                ShowInfo("AP mods not found!");
                return;
            }

            ShowInfo("Removing AP mods...");

            SafeDeleteDirectory(Path.Combine(pluginsPath, GetAPModFolderName()));
            SafeDeleteFile(Path.Combine(pluginsPath, ManagerFileName));
            DeleteOldVersionFiles();

            ShowInfo("AP mods removed successfully!");
            return;
        }

        bool hasOtherMods = HasOtherMods(Path.Combine(bepinexPath, "plugins"));

        if (fullClean && hasOtherMods && !pendingFullCleanConfirmation)
        {
            pendingFullCleanConfirmation = true;

            ShowConfirmation(
                "Other mods were detected.\nDo you REALLY want to fully delete BepInEx?",
                "ForceFullClean"
            );
            return;
        }

        pendingFullCleanConfirmation = false;

        ShowInfo("Removing mods...");

        string pluginsPath2 = Path.Combine(bepinexPath, "plugins");
        SafeDeleteDirectory(Path.Combine(pluginsPath2, GetAPModFolderName()));
        SafeDeleteFile(Path.Combine(pluginsPath2, ManagerFileName));
        DeleteOldVersionFiles();

        hasOtherMods = HasOtherMods(pluginsPath2);

        if (fullClean)
        {
            ShowInfo("Cleaning BepInEx...");

            SafeDeleteDirectory(bepinexPath);
            SafeDeleteFile(Path.Combine(rotNDPath, "winhttp.dll"));
            SafeDeleteFile(Path.Combine(rotNDPath, "doorstop_config.ini"));
            SafeDeleteFile(Path.Combine(rotNDPath, ".doorstop_version"));
            SafeDeleteFile(Path.Combine(rotNDPath, "changelog.txt"));
            SafeDeleteDirectory(Path.Combine(rotNDPath, "ArchipelagoData"));
            SafeDeleteDirectory(Path.Combine(rotNDPath, "Logs"));

            ShowInfo("Full clean completed!");
            return;
        }

        if (!hasOtherMods)
        {
            ShowInfo("Cleaning BepInEx...");

            SafeDeleteDirectory(bepinexPath);
            SafeDeleteFile(Path.Combine(rotNDPath, "winhttp.dll"));
            SafeDeleteFile(Path.Combine(rotNDPath, "doorstop_config.ini"));
            SafeDeleteFile(Path.Combine(rotNDPath, ".doorstop_version"));
            SafeDeleteFile(Path.Combine(rotNDPath, "changelog.txt"));
            SafeDeleteDirectory(Path.Combine(rotNDPath, "ArchipelagoData"));
            SafeDeleteDirectory(Path.Combine(rotNDPath, "Logs"));

            ShowInfo("Revert completed!");
        }
    }

    string FindAPModSourceFolder(string root)
    {
        if (!Directory.Exists(root))
            return "";

        // Take the subfolder of the zip (first folder at the root of the extracted files)
        foreach (string dir in Directory.GetDirectories(root))
        {
            if (Path.GetFileName(dir) == "__MACOSX")
                continue;

            return dir;
        }

        return "";
    }

    string ListTopLevel(string root)
    {
        if (!Directory.Exists(root))
            return "(extraction folder missing - download/extract failed)";

        string result = "";
        foreach (string d in Directory.GetDirectories(root))
            result += "[dir] " + Path.GetFileName(d) + "\n";
        foreach (string f in Directory.GetFiles(root))
            result += Path.GetFileName(f) + "\n";
        return string.IsNullOrEmpty(result) ? "(empty)" : result;
    }

    string ListDirectoryTree(string root)
    {
        if (!Directory.Exists(root))
            return "(missing)";

        string result = "";
        foreach (string e in Directory.GetFileSystemEntries(root, "*", SearchOption.AllDirectories))
            result += e.Substring(root.Length) + "\n";
        return result;
    }

    string GetAPModFolderName()
    {
        return PlayerPrefs.GetString(APModFolderPrefKey, "RiftArchipelago");
    }

    bool HasOtherMods(string pluginsPath)
    {
        if (!Directory.Exists(pluginsPath))
            return false;

        string[] files = Directory.GetFiles(pluginsPath);
        string[] dirs = Directory.GetDirectories(pluginsPath);

        foreach (string file in files)
        {
            string name = Path.GetFileName(file);

            // Whitelist version files
            if (name.StartsWith("RotND Archipelago Version") && name.EndsWith(".txt"))
                continue;

            // Whitelist our manager dll
            if (name == ManagerFileName)
                continue;

            return true;
        }

        foreach (string dir in dirs)
        {
            string dirName = Path.GetFileName(dir);

            // Whitelist our plugin directory
            if (dirName == GetAPModFolderName())
                continue;

            return true;
        }

        return false;
    }

    IEnumerator InstallFlow()
    {
        if (installAPWorldToggle == null || installAPWorldToggle.isOn)
        {
            ShowInfo("Installing APWorld...");
            yield return InstallAPWorld();
        }

        if (installBepInExToggle != null && installBepInExToggle.isOn)
        {
            ShowInfo("Installing BepInEx...");
            yield return InstallBepInEx();
        }

        if (installAPModToggle == null || installAPModToggle.isOn)
        {
            ShowInfo("Installing AP Mod...");
            yield return InstallAPMod();
        }

        if (installManagerToggle != null && installManagerToggle.isOn)
        {
            ShowInfo("Installing RotND Manager...");
            yield return InstallManager();
        }

        CreateVersionFile(apMod.url, bepInEx.url, apworld.url);

        if (secondLaunchToggle == null || secondLaunchToggle.isOn)
        {
            ShowInfo("Launching game...");
            LaunchGame();
        }
        else
        {
            ShowInfo("Installation complete!");
        }
    }

    IEnumerator InstallAPWorld()
    {
        lastApWorldInstallSuccess = false;

        while (!configLoaded)
        {
            UnityEngine.Debug.Log("Waiting for config to load...");
            yield return new WaitForSeconds(0.5f);
        }

        UnityEngine.Debug.Log("Config loaded. APWorld URL: " + apworld.url);

        if (string.IsNullOrEmpty(apworld.url))
        {
            ShowInfo("ERROR: APWorld URL is empty!");
            UnityEngine.Debug.LogError("APWorld URL not set!");
            yield break;
        }

        string fileName = apworld.fileName;
        if (string.IsNullOrEmpty(fileName))
        {
            fileName = apworld.url.Substring(apworld.url.LastIndexOf('/') + 1);

            if (fileName.Contains("?"))
                fileName = fileName.Substring(0, fileName.IndexOf("?"));

            UnityEngine.Debug.Log("Extracted filename from URL: " + fileName);
        }

        string localPath = Path.Combine(Application.persistentDataPath, fileName);

        UnityEngine.Debug.Log("Downloading APWorld from: " + apworld.url);
        UnityEngine.Debug.Log("Saving to: " + localPath);

        yield return DownloadFile(apworld.url, localPath);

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
        UnityEngine.Debug.Log("Starting download from: " + url);

        using (UnityEngine.Networking.UnityWebRequest request = UnityEngine.Networking.UnityWebRequest.Get(url))
        {
            request.downloadHandler = new UnityEngine.Networking.DownloadHandlerFile(savePath);
            request.timeout = 300; // 5 minutes

            yield return request.SendWebRequest();

            if (request.result != UnityEngine.Networking.UnityWebRequest.Result.Success)
            {
                UnityEngine.Debug.LogError("Download error: " + request.error);
                UnityEngine.Debug.LogError("Response code: " + request.responseCode);
            }
            else
            {
                UnityEngine.Debug.Log("Download complete! File size: " + new System.IO.FileInfo(savePath).Length + " bytes");
            }
        }
    }

    IEnumerator InstallAPMod()
    {
        while (!configLoaded)
        {
            UnityEngine.Debug.Log("[InstallAPMod] Waiting for config to load...");
            yield return null;
        }

        UnityEngine.Debug.Log("[InstallAPMod] Config loaded!");
        UnityEngine.Debug.Log("[InstallAPMod] apMod URL: " + apMod.url);

        string pluginsPath = Path.Combine(rotNDPath, "BepInEx", "plugins");
        string extractPath = Path.Combine(Application.persistentDataPath, "RiftArchipelagoModTemp");

        UnityEngine.Debug.Log("[InstallAPMod] Plugins path: " + pluginsPath);
        UnityEngine.Debug.Log("[InstallAPMod] Extract path: " + extractPath);

        if (string.IsNullOrEmpty(apMod.url))
        {
            UnityEngine.Debug.LogError("[InstallAPMod] ERROR: apMod.url is empty!");
            ShowInfo("ERROR: AP Mod URL is not set!");
            yield break;
        }

        Directory.CreateDirectory(pluginsPath);
        UnityEngine.Debug.Log("[InstallAPMod] Plugins directory created/verified");

        UnityEngine.Debug.Log("[InstallAPMod] Starting AP Mod download and extract...");
        yield return downloader.DownloadAndExtract(apMod, Application.persistentDataPath, extractPath);

        // Take the subfolder of the zip (no hardcoded name)
        string sourcePath = FindAPModSourceFolder(extractPath);

        if (string.IsNullOrEmpty(sourcePath))
        {
            UnityEngine.Debug.LogError("[InstallAPMod] ERROR: no mod folder found in extracted files. Content:\n" + ListDirectoryTree(extractPath));
            ShowInfo("ERROR: AP mod folder not found in download!\nZip content:\n" + ListTopLevel(extractPath));
            SafeDeleteDirectory(extractPath);
            yield break;
        }

        string modFolderName = Path.GetFileName(sourcePath);
        string destPath = Path.Combine(pluginsPath, modFolderName);

        UnityEngine.Debug.Log("[InstallAPMod] Source folder: " + sourcePath);

        // Remove the previously installed AP mod folder (name may have changed between versions)
        SafeDeleteDirectory(Path.Combine(pluginsPath, GetAPModFolderName()));
        SafeDeleteDirectory(destPath);

        UnityEngine.Debug.Log("[InstallAPMod] Copying " + modFolderName + " folder...");
        CopyDirectory(sourcePath, destPath);
        PlayerPrefs.SetString(APModFolderPrefKey, modFolderName);
        PlayerPrefs.Save();
        UnityEngine.Debug.Log("[InstallAPMod] " + modFolderName + " folder copied successfully!");

        SafeDeleteDirectory(extractPath);
        ShowInfo("AP Mod installed successfully!");
    }

    IEnumerator InstallBepInEx()
    {
        while (!configLoaded)
            yield return null;

        string extractPath = Path.Combine(Application.persistentDataPath, "BepInExTemp");

        yield return downloader.DownloadAndExtract(bepInEx, Application.persistentDataPath, extractPath);

        // Copy entire BepInEx contents to game root directory
        CopyDirectory(extractPath, rotNDPath);

        SafeDeleteDirectory(extractPath);
    }

    IEnumerator InstallManager()
    {
        while (!configLoaded)
            yield return null;

        if (string.IsNullOrEmpty(rotndMan.url))
        {
            UnityEngine.Debug.LogError("[InstallManager] rotndMan.url is empty!");
            ShowInfo("ERROR: Manager URL is empty!");
            yield break;
        }

        string pluginsPath = Path.Combine(rotNDPath, "BepInEx", "plugins");
        Directory.CreateDirectory(pluginsPath);

        string localPath = Path.Combine(Application.persistentDataPath, ManagerFileName);
        DeleteTempFile(localPath);

        UnityEngine.Debug.Log("[InstallManager] Downloading from: " + rotndMan.url);
        yield return DownloadFile(rotndMan.url, localPath);

        if (!File.Exists(localPath) || new FileInfo(localPath).Length == 0)
        {
            UnityEngine.Debug.LogError("[InstallManager] Download failed: " + localPath);
            ShowInfo("ERROR: Manager download failed!");
            DeleteTempFile(localPath);
            yield break;
        }

        string target = Path.Combine(pluginsPath, ManagerFileName);

        try
        {
            File.Copy(localPath, target, true);
            UnityEngine.Debug.Log("[InstallManager] Manager copied to: " + target);
            ShowInfo("RotND Manager installed successfully!");
        }
        catch (System.Exception e)
        {
            UnityEngine.Debug.LogError("[InstallManager] Failed to copy Manager: " + e.Message);
            ShowInfo("ERROR: Failed to install Manager\n" + e.Message);
        }

        DeleteTempFile(localPath);
    }

    IEnumerator BepInExOnlyFlow()
    {
        ShowInfo("Installing BepInEx...");
        yield return InstallBepInEx();

        if (secondLaunchToggle == null || secondLaunchToggle.isOn)
        {
            ShowInfo("Launching game...");
            LaunchGame();
        }
        else
        {
            ShowInfo("Installation complete!");
        }

        yield break;
    }

    IEnumerator APModOnlyFlow()
    {
        rotNDPath = GetRotNDPath();

        if (string.IsNullOrEmpty(rotNDPath))
            yield break;

        ShowInfo("Installing AP Mod...");
        yield return InstallAPMod();

        CreateVersionFile(apMod.url, bepInEx.url, apworld.url);

        if (secondLaunchToggle == null || secondLaunchToggle.isOn)
            LaunchGame();

        ShowInfo("Installation complete!");
    }

    IEnumerator ManagerOnlyFlow()
    {
        rotNDPath = GetRotNDPath();

        if (string.IsNullOrEmpty(rotNDPath))
            yield break;

        ShowInfo("Installing RotND Manager...");
        yield return InstallManager();

        if (secondLaunchToggle == null || secondLaunchToggle.isOn)
            LaunchGame();
    }

    void SafeDeleteFile(string path)
    {
        StartCoroutine(DeleteFileForce(path));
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

    void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);

        foreach (string file in Directory.GetFiles(source))
        {
            string dest = Path.Combine(destination, Path.GetFileName(file));
            File.Copy(file, dest, true);
        }

        foreach (string dir in Directory.GetDirectories(source))
        {
            string dest = Path.Combine(destination, Path.GetFileName(dir));
            CopyDirectory(dir, dest);
        }
    }

    void ShowInfo(string message)
    {
        if (infoPanel == null || infoText == null)
            return;

        infoText.text = message;
        infoPanel.SetActive(true);
    }

    void CloseInfoPanel()
    {
        if (infoPanel != null)
            infoPanel.SetActive(false);
    }

    void OnFullCleanChanged(bool value)
    {
        if (removeAPModsOnlyToggle != null)
        {
            removeAPModsOnlyToggle.isOn = false;
            removeAPModsOnlyToggle.interactable = !value;
        }
    }

    IEnumerator LoadRemoteConfig()
    {
        string url = "https://raw.githubusercontent.com/quackexclamationmark/Archipelago-Setup-Tool/refs/heads/main/RemoteConfig/config.json";

        UnityEngine.Networking.UnityWebRequest request = UnityEngine.Networking.UnityWebRequest.Get(url);
        yield return request.SendWebRequest();

        if (request.result != UnityEngine.Networking.UnityWebRequest.Result.Success)
        {
            UnityEngine.Debug.LogWarning("Config load failed (this is OK, config is optional): " + request.error);
            configLoaded = true;
            yield break;
        }

        try
        {
            remoteConfig = JsonUtility.FromJson<RotNDConfig>(request.downloadHandler.text);
            UnityEngine.Debug.Log("Remote config loaded successfully");
            ApplyRotNDConfig();
        }
        catch (System.Exception e)
        {
            UnityEngine.Debug.LogWarning("Config parsing failed (this is OK, config is optional): " + e.Message);
        }

        configLoaded = true;

        rotNDPath = GetRotNDPath();
    }

    void LaunchGame()
    {
        string exePath = Path.Combine(rotNDPath, "RiftOfTheNecroDancer.exe");

        if (File.Exists(exePath))
        {
            Process.Start(exePath);
        }
        else
        {
            UnityEngine.Debug.LogWarning("Game executable not found at: " + exePath);
        }
    }

    void CreateVersionFile(string apmodUrl, string bepinexUrl, string apworldUrl)
    {
        try
        {
            string apmodVersion = ExtractVersionFromUrl(apmodUrl, @"/releases/download/([^/]+)/");
            string bepinexVersion = ExtractVersionFromUrl(bepinexUrl, @"/releases/download/([^/]+)/");
            string apworldVersion = ExtractVersionFromUrl(apworldUrl, @"/([^/]+)\.apworld");

            string versionFileName = "RotND Archipelago Version " + apmodVersion + ".txt";
            string content = "Archipelago Setup Tool by quack!\n";
            content += "https://github.com/quackexclamationmark/Archipelago-Setup-Tool\n";
            content += "\n";
            content += "=== AP MOD ===\n";
            content += "Downloaded from: " + apmodUrl + "\n";
            content += "Version: " + apmodVersion + "\n";
            content += "\n";
            content += "=== APWORLD ===\n";
            content += "Downloaded from: " + apworldUrl + "\n";
            content += "Name: " + apworldVersion + ".apworld\n";
            content += "\n";
            content += "=== BEPINEX ===\n";
            content += "Downloaded from: " + bepinexUrl + "\n";
            content += "Version: " + bepinexVersion + "\n";
            content += "\n";
            content += "=== ROTND MANAGER ===\n";
            content += "Downloaded from: " + (rotndMan != null ? rotndMan.url : "") + "\n";
            content += "\n";
            content += "Downloaded at: " + System.DateTime.Now + "\n";

            DeleteOldVersionFiles();

            string rootVersionPath = Path.Combine(rotNDPath, versionFileName);
            File.WriteAllText(rootVersionPath, content);
            UnityEngine.Debug.Log("Version file created in root: " + rootVersionPath);

            string pluginsPath = Path.Combine(rotNDPath, "BepInEx", "plugins");
            if (Directory.Exists(pluginsPath))
            {
                string pluginsVersionPath = Path.Combine(pluginsPath, versionFileName);
                File.WriteAllText(pluginsVersionPath, content);
                UnityEngine.Debug.Log("Version file created in plugins: " + pluginsVersionPath);
            }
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
            System.Text.RegularExpressions.Regex pattern = new System.Text.RegularExpressions.Regex(@"RotND Archipelago Version .+\.txt");

            string[] rootFiles = Directory.GetFiles(rotNDPath);
            foreach (string file in rootFiles)
            {
                string fileName = Path.GetFileName(file);
                if (pattern.IsMatch(fileName))
                {
                    try
                    {
                        File.Delete(file);
                        UnityEngine.Debug.Log("Deleted old version file in root: " + fileName);
                    }
                    catch (System.Exception e)
                    {
                        UnityEngine.Debug.LogWarning("Could not delete old version file in root: " + e.Message);
                    }
                }
            }

            string pluginsPath = Path.Combine(rotNDPath, "BepInEx", "plugins");
            if (Directory.Exists(pluginsPath))
            {
                string[] pluginsFiles = Directory.GetFiles(pluginsPath);
                foreach (string file in pluginsFiles)
                {
                    string fileName = Path.GetFileName(file);
                    if (pattern.IsMatch(fileName))
                    {
                        try
                        {
                            File.Delete(file);
                            UnityEngine.Debug.Log("Deleted old version file in plugins: " + fileName);
                        }
                        catch (System.Exception e)
                        {
                            UnityEngine.Debug.LogWarning("Could not delete old version file in plugins: " + e.Message);
                        }
                    }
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
        System.Text.RegularExpressions.Regex regex = new System.Text.RegularExpressions.Regex(pattern);
        System.Text.RegularExpressions.Match match = regex.Match(url);

        if (match.Success)
            return match.Groups[1].Value;

        return "Unknown";
    }

    string GetRotNDPath()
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