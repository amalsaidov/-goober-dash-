using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class MenuButton : MonoBehaviour
{
    public enum Action
    {
        Play, Settings, SettingsBack,
        PlayAgain, GoToMainMenu,
        Resume, RestartFromPause, MainMenuFromPause,
        // Lobby
        LobbyHost, LobbyJoin, LobbyBack, LobbyStart, LobbyToggleBots,
        // Open lobby from main menu
        Multiplayer,
        // Maps system
        Create, CommunityMaps,
        // New landscape menu
        Heroes, Records, CharSelectBack, DifficultyBack,
        // Settings ▸ touch-controls layout editor (appended: enum values are serialized as ints)
        CustomizeControls,
        RecordsBack
    }

    public Action action;

    void Start()
    {
        GetComponent<Button>().onClick.AddListener(OnClick);
    }

    void OnClick()
    {
        Sfx.Play("click", 0.7f);
        switch (action)
        {
            case Action.Play:               MainMenuManager.Instance?.OnPlay();         break;
            case Action.Settings:           MainMenuManager.Instance?.OnSettings();     break;
            case Action.SettingsBack:       MainMenuManager.Instance?.OnSettingsBack(); break;
            case Action.PlayAgain:          MainMenuManager.Instance?.OnPlayAgain();    break;
            case Action.GoToMainMenu:       MainMenuManager.Instance?.OnGoToMainMenu(); break;
            case Action.Resume:             PauseManager.Instance?.Resume();            break;
            case Action.RestartFromPause:   PauseManager.Instance?.RestartGame();       break;
            case Action.MainMenuFromPause:  PauseManager.Instance?.GoToMainMenu();      break;
            case Action.LobbyHost:          LobbyPanelController.Instance?.OnHostClicked();       break;
            case Action.LobbyJoin:          LobbyPanelController.Instance?.OnJoinClicked();       break;
            case Action.LobbyBack:          LobbyPanelController.Instance?.OnBackClicked();       break;
            case Action.LobbyStart:         LobbyPanelController.Instance?.OnStartClicked();      break;
            case Action.LobbyToggleBots:    LobbyPanelController.Instance?.OnToggleBotsClicked(); break;
            case Action.Multiplayer:
                UIManager.Instance?.HideMainMenu();
                UIManager.Instance?.ShowLobbyPanel();
                break;
            case Action.Create:         MainMenuManager.Instance?.OnCreate();        break;
            case Action.CommunityMaps:  MainMenuManager.Instance?.OnCommunityMaps(); break;
            case Action.Heroes:         UIManager.Instance?.ShowCharSelect();        break;
            case Action.CharSelectBack: UIManager.Instance?.HideCharSelect();        break;
            case Action.Records:        MainMenuManager.Instance?.OnRecords();       break;
            case Action.DifficultyBack: MainMenuManager.Instance?.OnDifficultyBack(); break;
            case Action.CustomizeControls: TouchControlsOverlay.Ensure().BeginEdit();  break;
            case Action.RecordsBack:    UIManager.Instance?.HideRecords();           break;
        }
    }
}
