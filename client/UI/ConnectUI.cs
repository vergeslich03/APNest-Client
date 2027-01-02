using APNestClient.AP;
using APNestClient.ModLoader;
using APNestClient.Util;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Logger = APNestClient.ModLoader.Logger;
using Object = UnityEngine.Object;

namespace APNestClient.UI;

public class ConnectUI
{
    // parts of the cloned settings menu we don't need
    private static readonly string[] UnusedParts =
    {
        "TabsCtn",
        "ContentCtn/Content (Graphics)",
        "ContentCtn/Content (Audio)",
        "ContentCtn/Content (Controls)",
        "ContentCtn/Content (Controls)Gamepad",
        "ContentCtn/ButtonSecondaryUGUI (reset all)",
        "ContentCtn/Content (Game)/Scroll View/Scrollbar Vertical",
    };
    
    private readonly ModConfig _modConfig;
    private readonly APSession _apSession;

    private InputSystemSwitcher _inputSystemSwitcher;
    private GameObject _clipboard;

    private TMP_InputField _hostField;
    private TMP_InputField _portField;
    private TMP_InputField _slotField;
    private TMP_InputField _passwordField;
    private TMP_InputField _statusField;
    private Toggle _deathLinkToggle;
    
    private TextMeshProUGUI _statusLabel;

    private string _password;
    
    private PickUpZoomTarget ZoomTarget => _clipboard.GetComponentInChildren<PickUpZoomTarget>();
    
    public ConnectUI(ModConfig modConfig, APSession apSession)
    {
        _modConfig = modConfig;
        _apSession = apSession;
    }

    public void BuildClipboard()
    {
        _inputSystemSwitcher = GetInputSystemSwitcher();
        _clipboard = CloneSettingsClipboard();

        Transform settings = _clipboard.transform.Find("Canvas/Settings menu/Settings");
        SetText(settings.Find("Title Settings"), "Archipelago Settings");
        settings.Find("ContentCtn/Content (Game)/Scroll View").GetComponent<ScrollRect>().vertical = false;
        
        BuildRows(settings.Find("ContentCtn/Content (Game)/Scroll View/Viewport/Content/Layout"));

        Button connectButton = SetupButton(settings.Find("ContentCtn/SGButtonPrimaryUGUI (apply)"), OnConnectClicked);
        _statusLabel = connectButton.GetComponentInChildren<TextMeshProUGUI>(true);
        UnityUtil.DestroyComponent(_statusLabel.GetComponent<StaticLocalisedText>());

        SetupButton(settings.Find("ContentCtn/ButtonSecondaryUGUI (close)"), Hide);

        foreach (string part in UnusedParts)
        {
            Object.Destroy(settings.Find(part).gameObject);
        }

        RefreshStatus();
    }

    private static InputSystemSwitcher GetInputSystemSwitcher()
    {
        InputSystemSwitcher switcher = Object.FindObjectOfType<InputSystemSwitcher>();
        if (switcher != null)
        {
            return switcher;
        }
        
        // also search for disabled ones and use those
        InputSystemSwitcher[] allSwitchers = Resources.FindObjectsOfTypeAll<InputSystemSwitcher>();
        if (allSwitchers.Length > 0)
        {
            return allSwitchers[0];
        }
        
        Logger.Warning("No InputSystemSwitcher found, AP clipboard text input will likely not work correctly.");
        #if BEPINEX
        Logger.Warning("If you run into problems, please edit the settings manually here: <GameDir>/BepInEx/config/vergeslich03.apnestclient.cfg");
        #else
        Logger.Warning("If you run into problems, please edit the settings manually here: <GameDir>/UserData/MelonPreferences.cfg");
        #endif

        return null;
    }

    private static GameObject CloneSettingsClipboard()
    {
        Transform parent = GameObject.Find("MainMenu Interactable objects").transform;
        GameObject clone = Object.Instantiate(parent.Find("Clipboard Menu").gameObject, parent);
        clone.name = "AP Connection Menu";

        clone.GetComponentInChildren<Interactable>(true).enabled = false;
        foreach (BoxCollider collider in clone.GetComponentsInChildren<BoxCollider>(true))
        {
            if (collider.gameObject.name == "Settings Button")
            {
                collider.enabled = false;
            }
        }

        return clone;
    }

    private static void SetText(Transform target, string text)
    {
        UnityUtil.DestroyComponent(target.GetComponent<StaticLocalisedText>());
        target.GetComponent<TextMeshProUGUI>().text = text;
    }

    private void BuildRows(Transform layout)
    {
        GameObject template = layout.Find("TextfieldConsoleUGUI (DiscordKey)").gameObject;
        int originalRows = layout.childCount;

        _hostField = AddInputRow(template, "Host", "archipelago.gg", _modConfig.Host);
        _portField = AddInputRow(template, "Port", "38281", _modConfig.Port.ToString(), TMP_InputField.ContentType.IntegerNumber);
        _slotField = AddInputRow(template, "Slot", "IronNest", _modConfig.SlotName);
        _passwordField = AddInputRow(template, "Password", "", _password, TMP_InputField.ContentType.Password);
        _deathLinkToggle = AddToggleRow(layout.Find("ToggleConsoleUGUI (Outline)").gameObject, "DeathLink", _apSession.SetDeathLink);
        _statusField = AddRow(template, "Status", "");
        _statusField.readOnly = true;

        for (int i = 0; i < originalRows; i++)
        {
            Object.Destroy(layout.GetChild(i).gameObject);
        }
    }

    private TMP_InputField AddInputRow(
        GameObject template,
        string label,
        string placeholder,
        string value,
        TMP_InputField.ContentType contentType = TMP_InputField.ContentType.Standard
    )
    {
        TMP_InputField field = AddRow(template, label, placeholder);
        field.contentType = contentType;
        field.text = value;
        field.interactable = true;
        field.readOnly = false;
        
        CanvasGroup group = field.GetComponent<CanvasGroup>();
        if (group != null)
        {
            group.interactable = true;
            group.blocksRaycasts = true;
        }
        
        field.onSelect.AddListener((UnityAction<string>)(_ => SetTextInput(true)));
        field.onDeselect.AddListener((UnityAction<string>)(_ => SetTextInput(false)));
        
        return field;
    }
    
    private static Toggle AddToggleRow(GameObject template, string label, System.Action<bool> onChanged)
    {
        GameObject row = Object.Instantiate(template, template.transform.parent);
        row.name = "AP " + label;
        SetText(row.transform.Find("Label"), label);

        // binds the checkbox to the game's own setting, by name because it lives in a Kamgam assembly we don't reference
        UnityUtil.DestroyComponentByName(row, "ToggleUGUIResolver");

        Toggle toggle = row.GetComponent<Toggle>();
        // the bool passed to the callback always arrives as true, so read the actual state instead
        toggle.onValueChanged.AddListener((UnityAction<bool>)(_ => onChanged(toggle.isOn)));
        return toggle;
    }

    private TMP_InputField AddRow(GameObject template, string label, string placeholder)
    {
        GameObject row = Object.Instantiate(template, template.transform.parent);
        row.name = "AP " + label;
        SetText(row.transform.Find("Label"),  label);

        Transform field = row.transform.Find("InputField (TMP)");
        field.Find("Text Area/Placeholder").GetComponent<TextMeshProUGUI>().text = placeholder;
        
        // destroy connection to game's settings menu
        UnityUtil.DestroyComponent(row.GetComponent<UILeaderboardOptOutListener>());
        UnityUtil.DestroyComponent(field.GetComponent<InputFieldHelper>());
        
        return field.GetComponent<TMP_InputField>();
    }

    private void SetTextInput(bool enabled)
    {
        if (_inputSystemSwitcher == null)
        {
            return;
        }

        if (enabled)
        {
            _inputSystemSwitcher.EnableTextInput();
            return;
        }
        
        _inputSystemSwitcher.DisableTextInput();
    }
    
    private static Button SetupButton(Transform buttonObj, System.Action onClick)
    {
        Button button = buttonObj.GetComponent<Button>();
        UnityUtil.MutePersistentListeners(button.onClick);
        button.onClick.AddListener(onClick);
        return button;
    }
    
    private void OnConnectClicked()
    {
        if (_apSession.GetConnectionState() == APConnectionState.Connected)
        {
            _apSession.Disconnect();
        }
        else
        {
            SaveFields();
            _apSession.Connect(_modConfig.Host, _modConfig.Port, _modConfig.SlotName, _password);
        }

        RefreshStatus();
    }
    
    private void SaveFields()
    {
        _modConfig.Host = _hostField.text.Trim();
        _modConfig.SlotName = _slotField.text.Trim();
        _password = _passwordField.text;
        if (int.TryParse(_portField.text, out int port))
        {
            _modConfig.Port = port;
        }

        _modConfig.Save();
    }
    
    private void RefreshStatus()
    {
        APConnectionState state = _apSession.GetConnectionState();
        string reason = _apSession.GetLoginFailureReason();

        _statusLabel.text = state == APConnectionState.Connected ? "Disconnect" : "Connect";
        _statusField.text = state switch
        {
            APConnectionState.Connected => "Connected",
            APConnectionState.Failed => "Failed: " + (string.IsNullOrEmpty(reason) ? "unknown error" : reason),
            _ => "Not connected",
        };

        _deathLinkToggle.interactable = state == APConnectionState.Connected;
        _deathLinkToggle.SetIsOnWithoutNotify(state == APConnectionState.Connected && _apSession.DeathLinkEnabled);
    }
    
    private void Hide()
    {
        if (!ZoomTarget.IsHeld)
        {
            return;
        }

        ZoomTarget.Release();
        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }
        SetTextInput(false);
    }
    
    public void ToggleVisibility()
    {
        if (ZoomTarget.IsHeld)
        {
            Hide();
            return;
        }

        ZoomTarget.PickUp();
    }
}