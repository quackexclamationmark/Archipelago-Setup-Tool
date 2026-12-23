using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.IO;
using System.Collections;
using System.Diagnostics;
using Microsoft.Win32;

public class LethalCompanyManualDL : MonoBehaviour
{
    public FileDownloader downloader;

    [Header("LETHAL COMPANY FILES")]
    public FileDownloader.FileData apworld;
    public FileDownloader.FileData apMod;
    public FileDownloader.FileData bepInEx;
    public FileDownloader.FileData lethalAPI;
    public FileDownloader.FileData apScrap;
    public FileDownloader.FileData levelLoader;
    public FileDownloader.FileData lethalLib;
    public FileDownloader.FileData fixSerialize;
    public FileDownloader.FileData modData;
    public FileDownloader.FileData hook;
    public FileDownloader.FileData monoDetourBep5;
    public FileDownloader.FileData monoDetour;
    public FileDownloader.FileData mmhook;
    public FileDownloader.FileData detourContext;
    public FileDownloader.FileData pathfindingLib;
    public FileDownloader.FileData monkey;
    public FileDownloader.FileData dawnLib;

    [Header("GAME FOLDER NAMES")]
    public string steamGameFolderName = "Lethal Company";

    [Header("FEATURE TOGGLES")]
    public Toggle installAPWorldToggle;
    public Toggle installAPModToggle;
    public Toggle installBepInExToggle;
    public Toggle installDependenciesToggle;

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

    private Process lethalCompanyProcess;
    private string lethalCompanyPath;
    private string pendingAction;
    private bool pendingFullCleanConfirmation = false;
    private LethalCompanyConfig remoteConfig;
    private bool lastApWorldInstallSuccess = false;
    private bool configLoaded = false;

    [System.Serializable]
    public class LethalCompanyConfig
    {
        public string lethalcompanyAP;
        public string lethalcompanyBepInEx;
        public string lethalcompanyApworld;
        public string lethalcompanyLethalAPI;
        public string lethalcompanyAPScrap;
        public string lethalcompanyLevelLoader;
        public string lethalcompanyLethalLib;
        public string lethalcompanyFixSerialize;
        public string lethalcompanyModData;
        public string lethalcompanyHook;
        public string lethalcompanyMonoDetourBep5;
        public string lethalcompanyMonoDetour;
        public string lethalcompanyMMHook;
        public string lethalcompanyDetourContext;
        public string lethalcompanyPath;
        public string lethalcompanyMonkey;
        public string lethalcompanyDawnLib;
        public string[] steamSearchPaths;
        public string[] apSearchPaths;
    }

    void Start()
    {
        lethalCompanyPath = GetLethalCompanyPath();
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

    void OnFullCleanChanged(bool value)
    {
        if (removeAPModsOnlyToggle != null)
        {
            removeAPModsOnlyToggle.isOn = false;
            removeAPModsOnlyToggle.interactable = !value;
        }
    }

    void ApplyLethalCompanyConfig()
    {
        if (remoteConfig == null)
            return;

        apMod.url = remoteConfig.lethalcompanyAP;
        bepInEx.url = remoteConfig.lethalcompanyBepInEx;
        apworld.url = remoteConfig.lethalcompanyApworld;
        lethalAPI.url = remoteConfig.lethalcompanyLethalAPI;
        apScrap.url = remoteConfig.lethalcompanyAPScrap;
        levelLoader.url = remoteConfig.lethalcompanyLevelLoader;
        lethalLib.url = remoteConfig.lethalcompanyLethalLib;
        fixSerialize.url = remoteConfig.lethalcompanyFixSerialize;
        modData.url = remoteConfig.lethalcompanyModData;
        hook.url = remoteConfig.lethalcompanyHook;
        monoDetourBep5.url = remoteConfig.lethalcompanyMonoDetourBep5;
        monoDetour.url = remoteConfig.lethalcompanyMonoDetour;
        mmhook.url = remoteConfig.lethalcompanyMMHook;
        detourContext.url = remoteConfig.lethalcompanyDetourContext;
        pathfindingLib.url = remoteConfig.lethalcompanyPath;
        monkey.url = remoteConfig.lethalcompanyMonkey;
        dawnLib.url = remoteConfig.lethalcompanyDawnLib;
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

    // =========================================================
    // SETUP (logique alignée sur REPOManualDL.ExecuteSetup)
    // =========================================================
    private void ExecuteSetup()
    {
        lethalCompanyPath = GetLethalCompanyPath();

        bool apworldT = installAPWorldToggle == null || installAPWorldToggle.isOn;
        bool bepT = installBepInExToggle != null && installBepInExToggle.isOn;
        bool apmodT = installAPModToggle == null || installAPModToggle.isOn;
        bool depsT = installDependenciesToggle == null || installDependenciesToggle.isOn;

        bool needsGamePath = bepT || apmodT || depsT;

        if (needsGamePath && (string.IsNullOrEmpty(lethalCompanyPath) || !Directory.Exists(lethalCompanyPath)))
        {
            ShowInfo("Game path not found. Please check your installation.");
            return;
        }

        int count =
            (apworldT ? 1 : 0) +
            (bepT ? 1 : 0) +
            (apmodT ? 1 : 0) +
            (depsT ? 1 : 0);

        if (apworldT && count == 1) { StartCoroutine(APWorldOnlyFlow()); return; }
        if (bepT && count == 1) { StartCoroutine(BepInExOnlyFlow()); return; }
        if (apmodT && count == 1) { StartCoroutine(APModOnlyFlow()); return; }
        if (depsT && count == 1) { StartCoroutine(SingleFlow("Dependencies", InstallDependencies())); return; }

        if (count == 0)
        {
            ShowInfo("Please select at least one component to install.");
            return;
        }

        StartCoroutine(InstallFlow());
    }

    private void ExecuteRevert()
    {
        lethalCompanyPath = GetLethalCompanyPath();

        if (string.IsNullOrEmpty(lethalCompanyPath))
            return;

        string pluginsPath = Path.Combine(lethalCompanyPath, "BepInEx", "plugins");

        bool removeAP = removeAPModsOnlyToggle != null && removeAPModsOnlyToggle.isOn;
        bool fullClean = fullCleanBepInExToggle != null && fullCleanBepInExToggle.isOn;

        if (!removeAP && !fullClean)
        {
            ShowInfo("Please select at least one revert option.");
            return;
        }

        if (removeAP)
        {
            CleanupProcesses();

            if (!Directory.Exists(pluginsPath))
                return;

            ShowInfo("Removing AP mods...");

            SafeDeleteFile(Path.Combine(pluginsPath, "APLC.dll"));
            SafeDeleteFile(Path.Combine(pluginsPath, "Archipelago.MultiClient.Net.dll"));
            SafeDeleteFile(Path.Combine(pluginsPath, "Archipelago_Scrap.dll"));

            DeleteOldVersionFiles();

            ShowInfo("AP mods removed successfully!");
            return;
        }

        bool hasOtherMods = HasOtherMods(pluginsPath);

        if (hasOtherMods && !pendingFullCleanConfirmation)
        {
            pendingFullCleanConfirmation = true;

            ShowConfirmation(
                "Other mods were detected.\nDo you REALLY want to fully delete BepInEx?",
                "ForceFullClean"
            );
            return;
        }

        pendingFullCleanConfirmation = false;

        CleanupProcesses();

        ShowInfo("Removing mods...");

        SafeDeleteFile(Path.Combine(pluginsPath, "APLC.dll"));
        SafeDeleteFile(Path.Combine(pluginsPath, "Archipelago.MultiClient.Net.dll"));
        SafeDeleteFile(Path.Combine(pluginsPath, "Archipelago_Scrap.dll"));

        DeleteOldVersionFiles();

        if (fullClean)
        {
            ShowInfo("Cleaning BepInEx...");

            SafeDeleteDirectory(Path.Combine(lethalCompanyPath, "BepInEx"));
            SafeDeleteFile(Path.Combine(lethalCompanyPath, "winhttp.dll"));
            SafeDeleteFile(Path.Combine(lethalCompanyPath, "changelog.txt"));
            SafeDeleteFile(Path.Combine(lethalCompanyPath, "doorstop_config.ini"));
            SafeDeleteFile(Path.Combine(lethalCompanyPath, ".doorstop_version"));

            ShowInfo("Full clean completed!");
        }
        else
        {
            ShowInfo("Revert completed!");
        }
    }

    bool HasOtherMods(string pluginsPath)
    {
        if (!Directory.Exists(pluginsPath))
            return false;

        try
        {
            string[] files = Directory.GetFiles(pluginsPath);
            string[] dirs = Directory.GetDirectories(pluginsPath);

            foreach (string file in files)
            {
                string name = Path.GetFileName(file);

                if (name.StartsWith("LethalCompany APMod Version") && name.EndsWith(".txt"))
                    continue;

                if (name != "APLC.dll" &&
                    name != "Archipelago.MultiClient.Net.dll" &&
                    name != "Archipelago_Scrap.dll" &&
                    name != "LethalAPI.Terminal.dll" &&
                    name != "LethalLevelLoader.dll" &&
                    name != "LethalLib.dll" &&
                    name != "MaxWasUnavailable.LethalModDataLib.dll")
                    return true;
            }

            foreach (string dir in dirs)
            {
                string dirName = Path.GetFileName(dir);
                if (dirName != "MMHOOK" && dirName != "PathfindingLib")
                    return true;
            }

            return false;
        }
        catch
        {
            return false;
        }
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

        if (installDependenciesToggle == null || installDependenciesToggle.isOn)
            yield return InstallDependencies();

        CreateVersionFile(apMod.url, bepInEx.url, apworld.url, lethalAPI.url, apScrap.url, levelLoader.url, lethalLib.url, fixSerialize.url, modData.url, hook.url, monoDetourBep5.url, monoDetour.url);

        ShowInfo("Launching Lethal Company...");
        LaunchLC();

        yield return WaitForConfigFiles();

        CloseLethalCompany();

        yield return new WaitForSeconds(1f);

        if (secondLaunchToggle == null || secondLaunchToggle.isOn)
        {
            ShowInfo("Second launch...");
            LaunchLC();
        }
        else
        {
            ShowInfo("Installation complete!");
        }
    }

    // =========================================================
    // ONLY FLOWS (un seul composant sélectionné, inspiré de REPOManualDL)
    // =========================================================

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
            LaunchLC();
            yield return new WaitForSeconds(2f);
        }

        ShowInfo("Installation complete!");
    }

    IEnumerator BepInExOnlyFlow()
    {
        ShowInfo("Installing BepInEx...");
        yield return InstallBepInEx();

        if (secondLaunchToggle == null || secondLaunchToggle.isOn)
        {
            ShowInfo("Launching Lethal Company...");
            LaunchLC();
        }
        else
        {
            ShowInfo("Installation complete!");
        }

        yield break;
    }

    IEnumerator APModOnlyFlow()
    {
        ShowInfo("Installing AP Mod...");
        yield return InstallAPMod();

        CreateVersionFile(apMod.url, bepInEx.url, apworld.url, lethalAPI.url, apScrap.url, levelLoader.url, lethalLib.url, fixSerialize.url, modData.url, hook.url, monoDetourBep5.url, monoDetour.url);

        if (secondLaunchToggle == null || secondLaunchToggle.isOn)
        {
            ShowInfo("Launching Lethal Company...");
            LaunchLC();
        }
        else
        {
            ShowInfo("Installation complete!");
        }

        yield break;
    }

    IEnumerator SingleFlow(string label, IEnumerator install)
    {
        ShowInfo("Installing " + label + "...");
        yield return install;

        CreateVersionFile(apMod.url, bepInEx.url, apworld.url, lethalAPI.url, apScrap.url, levelLoader.url, lethalLib.url, fixSerialize.url, modData.url, hook.url, monoDetourBep5.url, monoDetour.url);

        if (secondLaunchToggle == null || secondLaunchToggle.isOn)
        {
            ShowInfo("Launching Lethal Company...");
            LaunchLC();
        }
        else
        {
            ShowInfo("Installation complete!");
        }
    }

    IEnumerator InstallDependencies()
    {
        ShowInfo("Installing LethalAPI...");
        yield return InstallLethalAPI();

        ShowInfo("Installing AP Scrap...");
        yield return InstallAPScrap();

        ShowInfo("Installing Level Loader...");
        yield return InstallLevelLoader();

        ShowInfo("Installing LethalLib...");
        yield return InstallLethalLib();

        ShowInfo("Installing Fix Serialize...");
        yield return InstallFixSerialize();

        ShowInfo("Installing Mod Data...");
        yield return InstallModData();

        ShowInfo("Installing Hook...");
        yield return InstallHook();

        ShowInfo("Installing MonoDetour BepInEx 5...");
        yield return InstallMonoDetourBep5();

        ShowInfo("Installing MonoDetour...");
        yield return InstallMonoDetour();

        ShowInfo("Installing MMHook...");
        yield return InstallMMHook();

        ShowInfo("Installing DetourContext...");
        yield return InstallDetourContext();

        ShowInfo("Installing PathfindingLib...");
        yield return InstallPathfindingLib();

        ShowInfo("Installing Monkey...");
        yield return InstallMonkey();

        ShowInfo("Installing DawnLib...");
        yield return InstallDawnLib();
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
                UnityEngine.Debug.Log("Cleaned up temporary APWorld file: " + localPath);
            }
        }
        catch (System.Exception e)
        {
            UnityEngine.Debug.LogWarning("Could not delete temporary APWorld file: " + e.Message);
        }
    }

    IEnumerator DownloadFile(string url, string savePath)
    {
        UnityEngine.Debug.Log("Starting download from: " + url);

        using (UnityEngine.Networking.UnityWebRequest request = UnityEngine.Networking.UnityWebRequest.Get(url))
        {
            request.downloadHandler = new UnityEngine.Networking.DownloadHandlerFile(savePath);

            yield return request.SendWebRequest();

            if (request.result != UnityEngine.Networking.UnityWebRequest.Result.Success)
            {
                UnityEngine.Debug.LogError("Download error: " + request.error);
            }
            else
            {
                UnityEngine.Debug.Log("Download complete!");
            }
        }
    }

    IEnumerator InstallAPMod()
    {
        while (!configLoaded)
            yield return null;

        string extractPath = Path.Combine(Application.persistentDataPath, "APModTemp");
        yield return downloader.DownloadAndExtract(apMod, Application.persistentDataPath, extractPath);

        string pluginsPath = Path.Combine(lethalCompanyPath, "BepInEx", "plugins");
        Directory.CreateDirectory(pluginsPath);

        CopyFileIfExists(extractPath, "APLC.dll", pluginsPath);
        CopyFileIfExists(extractPath, "Archipelago.MultiClient.Net.dll", pluginsPath);

        SafeDeleteDirectory(extractPath);
    }

    IEnumerator InstallLethalAPI()
    {
        while (!configLoaded)
            yield return null;

        string extractPath = Path.Combine(Application.persistentDataPath, "LethalAPITemp");
        yield return downloader.DownloadAndExtract(lethalAPI, Application.persistentDataPath, extractPath);

        string pluginsPath = Path.Combine(lethalCompanyPath, "BepInEx", "plugins");
        Directory.CreateDirectory(pluginsPath);

        CopyFileIfExists(Path.Combine(extractPath, "BepInEx", "plugins"), "LethalAPI.Terminal.dll", pluginsPath);

        SafeDeleteDirectory(extractPath);
    }

    IEnumerator InstallAPScrap()
    {
        while (!configLoaded)
            yield return null;

        string extractPath = Path.Combine(Application.persistentDataPath, "APScrapTemp");
        yield return downloader.DownloadAndExtract(apScrap, Application.persistentDataPath, extractPath);

        string pluginsPath = Path.Combine(lethalCompanyPath, "BepInEx", "plugins");
        Directory.CreateDirectory(pluginsPath);

        CopyFileIfExists(extractPath, "Archipelago_Scrap.dll", pluginsPath);

        SafeDeleteDirectory(extractPath);
    }

    IEnumerator InstallLevelLoader()
    {
        while (!configLoaded)
            yield return null;

        string extractPath = Path.Combine(Application.persistentDataPath, "LevelLoaderTemp");
        yield return downloader.DownloadAndExtract(levelLoader, Application.persistentDataPath, extractPath);

        string pluginsPath = Path.Combine(lethalCompanyPath, "BepInEx", "plugins");
        Directory.CreateDirectory(pluginsPath);

        CopyFileIfExists(Path.Combine(extractPath, "BepInEx", "plugins"), "LethalLevelLoader.dll", pluginsPath);

        SafeDeleteDirectory(extractPath);
    }

    IEnumerator InstallLethalLib()
    {
        while (!configLoaded)
            yield return null;

        string extractPath = Path.Combine(Application.persistentDataPath, "LethalLibTemp");
        yield return downloader.DownloadAndExtract(lethalLib, Application.persistentDataPath, extractPath);

        string pluginsPath = Path.Combine(lethalCompanyPath, "BepInEx", "plugins");
        Directory.CreateDirectory(pluginsPath);

        CopyFileIfExists(Path.Combine(extractPath, "plugins", "LethalLib"), "LethalLib.dll", pluginsPath);

        SafeDeleteDirectory(extractPath);
    }

    IEnumerator InstallFixSerialize()
    {
        while (!configLoaded)
            yield return null;

        string extractPath = Path.Combine(Application.persistentDataPath, "FixSerializeTemp");
        yield return downloader.DownloadAndExtract(fixSerialize, Application.persistentDataPath, extractPath);

        string patchersPath = Path.Combine(lethalCompanyPath, "BepInEx", "patchers");
        Directory.CreateDirectory(patchersPath);

        string fixSerializeSourcePath = Path.Combine(extractPath, "BepInEx", "patchers", "FixPluginTypesSerialization");

        if (Directory.Exists(fixSerializeSourcePath))
        {
            CopyFileIfExists(fixSerializeSourcePath, "FixPluginTypesSerialization.dll", patchersPath);
            CopyFileIfExists(fixSerializeSourcePath, "Microsoft.Deployment.Compression.Cab.dll", patchersPath);
            CopyFileIfExists(fixSerializeSourcePath, "Microsoft.Deployment.Compression.dll", patchersPath);
        }
        else
        {
            UnityEngine.Debug.LogWarning("FixSerialize source folder not found: " + fixSerializeSourcePath);
        }

        string configPath = Path.Combine(lethalCompanyPath, "BepInEx", "config");
        Directory.CreateDirectory(configPath);
        CopyFileIfExists(Path.Combine(extractPath, "BepInEx", "config"), "FixPluginTypesSerialization.cfg", configPath);

        SafeDeleteDirectory(extractPath);
    }

    IEnumerator InstallModData()
    {
        while (!configLoaded)
            yield return null;

        string extractPath = Path.Combine(Application.persistentDataPath, "ModDataTemp");
        yield return downloader.DownloadAndExtract(modData, Application.persistentDataPath, extractPath);

        string pluginsPath = Path.Combine(lethalCompanyPath, "BepInEx", "plugins");
        Directory.CreateDirectory(pluginsPath);

        CopyFileIfExists(Path.Combine(extractPath, "BepInEx", "plugins", "LethalModDataLib"), "MaxWasUnavailable.LethalModDataLib.dll", pluginsPath);

        SafeDeleteDirectory(extractPath);
    }

    // =========================================================
    // ZIP COPIES PAR DOSSIER
    // =========================================================

    IEnumerator InstallHook()
    {
        yield return InstallZipFolders(hook, "HookTemp", BepInExDir(), "BepInEx/core", "BepInEx/patchers");
    }

    IEnumerator InstallMMHook()
    {
        yield return InstallZipFolders(mmhook, "MMHookTemp", BepInExDir(), "config", "patchers");
    }

    IEnumerator InstallDetourContext()
    {
        yield return InstallZipFolders(detourContext, "DetourContextTemp", BepInExDir(), "patchers");
    }

    IEnumerator InstallPathfindingLib()
    {
        // "" = tout le contenu du zip
        string target = Path.Combine(BepInExDir(), "plugins", "PathfindingLib");
        yield return InstallZipFolders(pathfindingLib, "PathfindingLibTemp", target, "");
    }

    IEnumerator InstallMonkey()
    {
        yield return InstallZipFolders(monkey, "MonkeyTemp", BepInExDir(), "BepInEx/patchers");
    }

    IEnumerator InstallDawnLib()
    {
        yield return InstallZipFolders(dawnLib, "DawnLibTemp", BepInExDir(), "BepInEx/plugins");
    }

    string BepInExDir()
    {
        return Path.Combine(lethalCompanyPath, "BepInEx");
    }

    // Copie chaque dossier du zip dans targetDir, en gardant son nom
    IEnumerator InstallZipFolders(FileDownloader.FileData data, string tempName, string targetDir, params string[] folders)
    {
        while (!configLoaded)
            yield return null;

        if (string.IsNullOrEmpty(data.url))
        {
            UnityEngine.Debug.LogWarning("URL missing for " + tempName);
            yield break;
        }

        string extractPath = Path.Combine(Application.persistentDataPath, tempName);
        SafeDeleteDirectory(extractPath);

        // Nom de fichier toujours valide, même si l'Inspector ou l'URL finit par "/"
        data.fileName = tempName + ".zip";

        yield return downloader.DownloadAndExtract(data, Application.persistentDataPath, extractPath);

        foreach (string folder in folders)
        {
            string source = Path.Combine(extractPath, folder);

            if (Directory.Exists(source))
                CopyDirectory(source, Path.Combine(targetDir, Path.GetFileName(folder)));
            else
                UnityEngine.Debug.LogWarning("Folder not found in zip: " + source);
        }

        SafeDeleteDirectory(extractPath);
    }

    IEnumerator InstallMonoDetourBep5()
    {
        while (!configLoaded)
            yield return null;

        string extractPath = Path.Combine(Application.persistentDataPath, "MonoDetourBep5Temp");
        yield return downloader.DownloadAndExtract(monoDetourBep5, Application.persistentDataPath, extractPath);

        string patchersPath = Path.Combine(lethalCompanyPath, "BepInEx", "patchers");
        Directory.CreateDirectory(patchersPath);

        string corePath = Path.Combine(lethalCompanyPath, "BepInEx", "core");
        Directory.CreateDirectory(corePath);

        CopyFileIfExists(Path.Combine(extractPath, "core"), "com.github.MonoDetour.Interop.HarmonyX.dll", corePath);
        CopyFileIfExists(Path.Combine(extractPath, "patchers"), "0.com.github.MonoDetour.BepInEx.5.dll", patchersPath);

        SafeDeleteDirectory(extractPath);
    }

    IEnumerator InstallMonoDetour()
    {
        while (!configLoaded)
            yield return null;

        string extractPath = Path.Combine(Application.persistentDataPath, "MonoDetourTemp");
        yield return downloader.DownloadAndExtract(monoDetour, Application.persistentDataPath, extractPath);

        string corePath = Path.Combine(lethalCompanyPath, "BepInEx", "core");
        Directory.CreateDirectory(corePath);

        CopyFileIfExists(Path.Combine(extractPath, "core"), "com.github.MonoDetour.Bindings.Reorg.dll", corePath);
        CopyFileIfExists(Path.Combine(extractPath, "core"), "com.github.MonoDetour.dll", corePath);
        CopyFileIfExists(Path.Combine(extractPath, "core"), "com.github.MonoDetour.Reflection.dll", corePath);

        SafeDeleteDirectory(extractPath);
    }


    IEnumerator InstallBepInEx()
    {
        while (!configLoaded)
            yield return null;

        string extractPath = Path.Combine(Application.persistentDataPath, "BepInExTemp");

        yield return downloader.DownloadAndExtract(bepInEx, Application.persistentDataPath, extractPath);

        MoveDirectory(extractPath, lethalCompanyPath);

        SafeDeleteDirectory(extractPath);
    }

    IEnumerator WaitForConfigFiles()
    {
        string cfg = Path.Combine(lethalCompanyPath, "BepInEx", "config", "BepInEx.cfg");

        float timeout = 30f;
        float timer = 0f;

        while (!File.Exists(cfg) && timer < timeout)
        {
            timer += 1f;
            yield return new WaitForSeconds(1f);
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
            remoteConfig = JsonUtility.FromJson<LethalCompanyConfig>(request.downloadHandler.text);
            UnityEngine.Debug.Log("Remote config loaded successfully");
            ApplyLethalCompanyConfig();
        }
        catch (System.Exception e)
        {
            UnityEngine.Debug.LogWarning("Config parsing failed (this is OK, config is optional): " + e.Message);
        }

        configLoaded = true;

        lethalCompanyPath = GetLethalCompanyPath();
    }

    void LaunchLC()
    {
        string exePath = Path.Combine(lethalCompanyPath, "Lethal Company.exe");

        if (File.Exists(exePath))
        {
            try
            {
                lethalCompanyProcess = Process.Start(exePath);
                UnityEngine.Debug.Log("Lethal Company launched successfully!");
            }
            catch (System.Exception e)
            {
                ShowInfo("Error launching Lethal Company:\n" + e.Message);
                UnityEngine.Debug.LogError("Launch error: " + e);
            }
        }
    }

    void CloseLethalCompany()
    {
        try
        {
            if (lethalCompanyProcess != null && !lethalCompanyProcess.HasExited)
            {
                lethalCompanyProcess.Kill();
                lethalCompanyProcess.Dispose();
                lethalCompanyProcess = null;
            }
        }
        catch { }
    }

    void CleanupProcesses()
    {
        CloseLethalCompany();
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
        if (!Directory.Exists(path))
            return;

        try
        {
            Directory.Delete(path, true);
        }
        catch
        {
            try
            {
                foreach (string file in Directory.GetFiles(path, "*", SearchOption.AllDirectories))
                {
                    try
                    {
                        File.SetAttributes(file, FileAttributes.Normal);
                        File.Delete(file);
                    }
                    catch { }
                }
                Directory.Delete(path, true);
            }
            catch { }
        }
    }

    void CopyFileIfExists(string sourceDir, string fileName, string targetDir)
    {
        string sourcePath = Path.Combine(sourceDir, fileName);

        if (File.Exists(sourcePath))
        {
            string targetPath = Path.Combine(targetDir, fileName);
            File.Copy(sourcePath, targetPath, true);
            UnityEngine.Debug.Log("Copied: " + fileName);
        }
        else
        {
            UnityEngine.Debug.LogWarning("File not found: " + sourcePath);
        }
    }

    void CopyDirectory(string source, string target)
    {
        if (!Directory.Exists(source))
            return;

        if (!Directory.Exists(target))
            Directory.CreateDirectory(target);

        try
        {
            foreach (string file in Directory.GetFiles(source))
            {
                string destFile = Path.Combine(target, Path.GetFileName(file));
                File.Copy(file, destFile, true);
            }

            foreach (string dir in Directory.GetDirectories(source))
            {
                string destDir = Path.Combine(target, Path.GetFileName(dir));
                CopyDirectory(dir, destDir);
            }
        }
        catch (System.Exception e)
        {
            UnityEngine.Debug.LogError("Error copying directory: " + e.Message);
        }
    }

    void MoveDirectory(string source, string target)
    {
        if (!Directory.Exists(source))
            return;

        try
        {
            CopyDirectory(source, target);
            SafeDeleteDirectory(source);
        }
        catch (System.Exception e)
        {
            UnityEngine.Debug.LogError("Error moving directory: " + e.Message);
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

    string GetLethalCompanyPath()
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

    // =========================================================
    // VERSION FILE MANAGEMENT
    // =========================================================

    void CreateVersionFile(string apmodUrl, string bepinexUrl, string apworldUrl, string lethalApiUrl, string apScrapUrl, string levelLoaderUrl, string lethalLibUrl, string fixSerializeUrl, string modDataUrl, string hookUrl, string monoDetourBep5Url, string monoDetourUrl)
    {
        try
        {
            string apmodVersion = ExtractVersionFromUrl(apmodUrl, @"/download/[^/]+/[^/]+/([^/]+)/?$");
            string bepinexVersion = ExtractVersionFromUrl(bepinexUrl, @"/releases/download/([^/]+)/");
            string apworldVersion = ExtractVersionFromUrl(apworldUrl, "");
            string lethalApiVersion = ExtractVersionFromUrl(lethalApiUrl, @"(?:/releases/download/|/download/[^/]+/[^/]+/)([^/]+)/?$");
            string apScrapVersion = ExtractVersionFromUrl(apScrapUrl, @"(?:/releases/download/|/download/[^/]+/[^/]+/)([^/]+)/?$");
            string levelLoaderVersion = ExtractVersionFromUrl(levelLoaderUrl, @"(?:/releases/download/|/download/[^/]+/[^/]+/)([^/]+)/?$");
            string lethalLibVersion = ExtractVersionFromUrl(lethalLibUrl, @"(?:/releases/download/|/download/[^/]+/[^/]+/)([^/]+)/?$");
            string fixSerializeVersion = ExtractVersionFromUrl(fixSerializeUrl, @"(?:/releases/download/|/download/[^/]+/[^/]+/)([^/]+)/?$");
            string modDataVersion = ExtractVersionFromUrl(modDataUrl, @"(?:/releases/download/|/download/[^/]+/[^/]+/)([^/]+)/?$");
            string hookVersion = ExtractVersionFromUrl(hookUrl, @"(?:/releases/download/|/download/[^/]+/[^/]+/)([^/]+)/?$");
            string monoDetourBep5Version = ExtractVersionFromUrl(monoDetourBep5Url, @"(?:/releases/download/|/download/[^/]+/[^/]+/)([^/]+)/?$");
            string monoDetourVersion = ExtractVersionFromUrl(monoDetourUrl, @"(?:/releases/download/|/download/[^/]+/[^/]+/)([^/]+)/?$");

            string versionFileName = "LethalCompany APMod Version " + apmodVersion + ".txt";
            string content = "Archipelago Setup Tool by quack!\n";
            content += "https://github.com/quackexclamationmark/Archipelago-Setup-Tool\n";
            content += "\n";
            content += "=== AP MOD ===\n";
            content += "Downloaded from: " + apmodUrl + "\n";
            content += "Version: " + apmodVersion + "\n";
            content += "\n";
            content += "=== BEPINEX ===\n";
            content += "Downloaded from: " + bepinexUrl + "\n";
            content += "Version: " + bepinexVersion + "\n";
            content += "\n";
            content += "=== APWORLD ===\n";
            content += "Downloaded from: " + apworldUrl + "\n";
            content += "Version: " + apworldVersion + "\n";
            content += "\n";
            content += "=== LETHAL API ===\n";
            content += "Downloaded from: " + lethalApiUrl + "\n";
            content += "Version: " + lethalApiVersion + "\n";
            content += "\n";
            content += "=== AP SCRAP ===\n";
            content += "Downloaded from: " + apScrapUrl + "\n";
            content += "Version: " + apScrapVersion + "\n";
            content += "\n";
            content += "=== LEVEL LOADER ===\n";
            content += "Downloaded from: " + levelLoaderUrl + "\n";
            content += "Version: " + levelLoaderVersion + "\n";
            content += "\n";
            content += "=== LETHAL LIB ===\n";
            content += "Downloaded from: " + lethalLibUrl + "\n";
            content += "Version: " + lethalLibVersion + "\n";
            content += "\n";
            content += "=== FIX SERIALIZE ===\n";
            content += "Downloaded from: " + fixSerializeUrl + "\n";
            content += "Version: " + fixSerializeVersion + "\n";
            content += "\n";
            content += "=== MOD DATA ===\n";
            content += "Downloaded from: " + modDataUrl + "\n";
            content += "Version: " + modDataVersion + "\n";
            content += "\n";
            content += "=== HOOK ===\n";
            content += "Downloaded from: " + hookUrl + "\n";
            content += "Version: " + hookVersion + "\n";
            content += "\n";
            content += "=== MONO DETOUR BEP5 ===\n";
            content += "Downloaded from: " + monoDetourBep5Url + "\n";
            content += "Version: " + monoDetourBep5Version + "\n";
            content += "\n";
            content += "=== MONO DETOUR ===\n";
            content += "Downloaded from: " + monoDetourUrl + "\n";
            content += "Version: " + monoDetourVersion + "\n";
            content += "\n";
            content += "=== OTHER LIBS ===\n";
            foreach (string url in new[] { mmhook.url, detourContext.url, pathfindingLib.url, monkey.url, dawnLib.url })
                content += "Downloaded from: " + url + "\nVersion: " + ExtractVersionFromUrl(url, "") + "\n";
            content += "\n";
            content += "Downloaded at: " + System.DateTime.Now + "\n";

            DeleteOldVersionFiles();

            string rootVersionPath = Path.Combine(lethalCompanyPath, versionFileName);
            File.WriteAllText(rootVersionPath, content);
            UnityEngine.Debug.Log("Version file created in root: " + rootVersionPath);

            string pluginsPath = Path.Combine(lethalCompanyPath, "BepInEx", "plugins");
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
            System.Text.RegularExpressions.Regex pattern = new System.Text.RegularExpressions.Regex(@"LethalCompany APMod Version .+\.txt");

            string[] rootFiles = Directory.GetFiles(lethalCompanyPath);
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

            string pluginsPath = Path.Combine(lethalCompanyPath, "BepInEx", "plugins");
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
        // Pattern pour Thunderstore: https://thunderstore.io/package/download/Author/Package/VERSION/
        System.Text.RegularExpressions.Regex thunderstorePattern = new System.Text.RegularExpressions.Regex(@"thunderstore\.io/package/download/[^/]+/[^/]+/([^/]+)/?$");
        System.Text.RegularExpressions.Match thunderstoreMatch = thunderstorePattern.Match(url);

        if (thunderstoreMatch.Success)
            return thunderstoreMatch.Groups[1].Value;

        System.Text.RegularExpressions.Regex githubPattern = new System.Text.RegularExpressions.Regex(@"/releases/download/([^/]+)/");
        System.Text.RegularExpressions.Match githubMatch = githubPattern.Match(url);

        if (githubMatch.Success)
            return githubMatch.Groups[1].Value;

        return "Unknown";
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