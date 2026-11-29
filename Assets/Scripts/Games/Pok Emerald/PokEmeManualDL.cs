using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.IO;
using System.Collections;
using System;
using System.Text;
using System.Text.RegularExpressions;

public class PokeEmeManualDL : MonoBehaviour
{
    private const string BizHawkSettingsFileName = "config.ini";
    private const string BizHawkConfigPresetUrl =
        "https://raw.githubusercontent.com/quackexclamationmark/Archipelago-Setup-Tool/refs/heads/main/RemoteConfig/ConfigFilesPresets/config.in%20(bizhawk)";

    public FileDownloader downloader;

    [Header("BIZHAWK (script réutilisable)")]
    public BizHawkSetupManager bizHawkSetup;

    [Header("GAME FILES")]
    public FileDownloader.FileData pokemonemeraldBizHawk;

    [Header("INSTALL BUTTON")]
    public Button installButton;

    [Header("CONFIRMATION PANEL")]
    public GameObject confirmationPanel;
    public TextMeshProUGUI confirmationMessage;
    public Button confirmButton;
    public Button cancelButton;

    [Header("INFO PANEL")]
    public GameObject infoPanel;
    public TextMeshProUGUI infoText;
    public Button infoOkButton;

    private bool configLoaded = false;
    private bool listenersAdded = false;
    private RemoteConfig remoteConfig;
    private string pendingAction = "";
    private bool isSetupRunning = false;

    [Serializable]
    public class RemoteConfig
    {
        public string pokemonemeraldBizHawk;
    }

    void Start()
    {
        if (infoPanel != null)
            infoPanel.SetActive(false);

        if (confirmationPanel != null)
            confirmationPanel.SetActive(false);

        if (!listenersAdded)
        {
            listenersAdded = true;

            if (infoOkButton != null)
                infoOkButton.onClick.AddListener(CloseInfoPanel);

            if (confirmButton != null)
                confirmButton.onClick.AddListener(OnConfirm);

            if (cancelButton != null)
                cancelButton.onClick.AddListener(OnCancel);

            if (installButton != null)
                installButton.onClick.AddListener(() => ShowConfirmation("Are you sure you want to install/setup BizHawk?", "Setup"));
        }

        StartCoroutine(LoadRemoteConfig());
    }

    // Initialisé à chaque ouverture de la page pour que le panel BizHawk s'affiche
    void OnEnable()
    {
        if (bizHawkSetup != null)
            bizHawkSetup.Initialize(ShowInfo);
        else
            UnityEngine.Debug.LogWarning("BizHawkSetupManager is not assigned!");
    }

    void ShowConfirmation(string message, string action)
    {
        pendingAction = action;
        if (confirmationMessage != null)
            confirmationMessage.text = message;
        if (confirmationPanel != null)
            confirmationPanel.SetActive(true);
    }

    void OnConfirm()
    {
        if (confirmationPanel != null)
            confirmationPanel.SetActive(false);

        if (string.IsNullOrEmpty(pendingAction))
            return;

        if (pendingAction == "Setup")
            ExecuteSetup();

        pendingAction = "";
    }

    void OnCancel()
    {
        if (confirmationPanel != null)
            confirmationPanel.SetActive(false);
        pendingAction = "";
    }

    void ExecuteSetup()
    {
        if (isSetupRunning)
        {
            ShowInfo("Setup is already running!");
            return;
        }

        if (bizHawkSetup == null)
        {
            ShowInfo("ERROR: BizHawkSetupManager not assigned!");
            return;
        }

        StartCoroutine(SetupFlow());
    }

    IEnumerator SetupFlow()
    {
        isSetupRunning = true;

        try
        {
            if (!configLoaded)
            {
                ShowInfo("Loading configuration, please wait...");
                yield return new WaitUntil(() => configLoaded);
            }

            // BizHawk déjà enregistré (dossier connu) : on n'installe pas, on configure seulement.
            if (!bizHawkSetup.IsBizHawkLocked)
            {
                bool bizOk = false;
                yield return bizHawkSetup.InstallBizHawk(pokemonemeraldBizHawk, ShowInfo, ok => bizOk = ok);

                if (!bizOk)
                    yield break;
            }

            if (!string.IsNullOrEmpty(bizHawkSetup.BizHawkDirectory))
            {
                ShowInfo("Configuring BizHawk...");
                yield return new WaitForSeconds(0.5f);

                bool settingsOk = false;
                yield return ApplyBizHawkSettings(ok => settingsOk = ok);

                if (!settingsOk)
                    yield break;
            }

            ShowInfo("Installation complete!");
        }
        finally
        {
            isSetupRunning = false;
        }
    }

    IEnumerator DownloadText(string url, Action<string> onDone)
    {
        UnityEngine.Debug.Log("Downloading text from: " + url);

        using (UnityEngine.Networking.UnityWebRequest request = UnityEngine.Networking.UnityWebRequest.Get(url))
        {
            request.timeout = 30;

            yield return request.SendWebRequest();

            if (request.result != UnityEngine.Networking.UnityWebRequest.Result.Success)
            {
                UnityEngine.Debug.LogError("Text download error: " + request.error + " (code " + request.responseCode + ")");
                onDone(null);
                yield break;
            }

            onDone(request.downloadHandler.text.TrimStart('\uFEFF'));
        }
    }

    IEnumerator LoadRemoteConfig()
    {
        string url = "https://raw.githubusercontent.com/quackexclamationmark/Archipelago-Setup-Tool/refs/heads/main/RemoteConfig/config.json";

        using (var request = UnityEngine.Networking.UnityWebRequest.Get(url))
        {
            yield return request.SendWebRequest();

            if (request.result != UnityEngine.Networking.UnityWebRequest.Result.Success)
            {
                UnityEngine.Debug.LogError("Config load failed: " + request.error);
                configLoaded = true;
                yield break;
            }

            try
            {
                remoteConfig = JsonUtility.FromJson<RemoteConfig>(request.downloadHandler.text);
                ApplyRemoteConfig();
                UnityEngine.Debug.Log("Remote config loaded successfully");
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogError("Failed to parse config: " + e.Message);
            }
        }

        configLoaded = true;
        UnityEngine.Debug.Log("Config marked as loaded");
    }

    void ApplyRemoteConfig()
    {
        if (remoteConfig == null)
            return;

        pokemonemeraldBizHawk.url = remoteConfig.pokemonemeraldBizHawk;
        UnityEngine.Debug.Log("Applied pokemonemeraldBizHawk URL: " + pokemonemeraldBizHawk.url);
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

    // ------------------------------------------------------------------
    // BizHawk config.ini
    // ------------------------------------------------------------------

    IEnumerator ApplyBizHawkSettings(Action<bool> onComplete)
    {
        string dir = bizHawkSetup != null ? bizHawkSetup.BizHawkDirectory : "";

        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
        {
            onComplete(true);
            yield break;
        }

        string path = Path.Combine(dir, BizHawkSettingsFileName);

        // Pas de config.ini : on le crée depuis le preset, sans lancer EmuHawk.
        // S'il existe déjà, on le conserve et on se contente de le corriger.
        if (!File.Exists(path))
        {
            ShowInfo("Creating BizHawk configuration...");

            string preset = null;
            yield return DownloadText(BizHawkConfigPresetUrl, text => preset = text);

            if (string.IsNullOrEmpty(preset) || preset.IndexOf('{') < 0)
            {
                ShowInfo("ERROR: Failed to download the BizHawk configuration preset.");
                onComplete(false);
                yield break;
            }

            string writeError = null;

            try
            {
                File.WriteAllText(path, preset, new UTF8Encoding(false));
                UnityEngine.Debug.Log("BizHawk config.ini created from preset at: " + path);
            }
            catch (Exception e)
            {
                writeError = e.Message;
                UnityEngine.Debug.LogError("Failed to write config.ini: " + e.Message);
            }

            if (writeError != null)
            {
                ShowInfo("ERROR: Failed to create " + BizHawkSettingsFileName + "\n" + writeError);
                onComplete(false);
                yield break;
            }
        }

        onComplete(WriteBizHawkSettings(path));
    }

    bool WriteBizHawkSettings(string path)
    {
        try
        {
            string text = File.ReadAllText(path);
            if (text.IndexOf('{') < 0)
                text = "{}";

            string original = text;

            text = SetRootBool(text, "RunInBackground", true);

            if (text != original)
                File.WriteAllText(path, text, new UTF8Encoding(false));

            return true;
        }
        catch (Exception e)
        {
            UnityEngine.Debug.LogError("Failed to update BizHawk settings: " + e.Message);
            ShowInfo("ERROR: Failed to update BizHawk settings\n" + e.Message);
            return false;
        }
    }

    private static string SetRootBool(string text, string key, bool value)
    {
        string literal = value ? "true" : "false";
        Match m = Regex.Match(text, "\"" + Regex.Escape(key) + "\"\\s*:\\s*(true|false)");

        if (m.Success)
        {
            Group g = m.Groups[1];
            if (g.Value == literal)
                return text;
            return text.Substring(0, g.Index) + literal + text.Substring(g.Index + g.Length);
        }

        return InsertIntoObject(text, text.IndexOf('{'), "\"" + key + "\": " + literal);
    }

    private static string Indent(string value, string prefix)
    {
        return prefix + value.Replace("\n", "\n" + prefix);
    }

    private static string InsertIntoObject(string text, int braceIndex, string entry)
    {
        string baseIndent = LineIndent(text, braceIndex);
        string formatted = Indent(entry, baseIndent + "  ");

        int next = braceIndex + 1;
        while (next < text.Length && char.IsWhiteSpace(text[next]))
            next++;

        if (next < text.Length && text[next] == '}')
            return text.Substring(0, braceIndex + 1) + "\n" + formatted + "\n" + baseIndent + text.Substring(next);

        return text.Substring(0, braceIndex + 1) + "\n" + formatted + "," + text.Substring(braceIndex + 1);
    }

    private static string LineIndent(string text, int index)
    {
        int lineStart = index > 0 ? text.LastIndexOf('\n', index - 1) + 1 : 0;
        int i = lineStart;
        while (i < text.Length && (text[i] == ' ' || text[i] == '\t'))
            i++;
        return text.Substring(lineStart, i - lineStart);
    }
}