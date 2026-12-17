# SAKURA DASH — backend contract (planned)

The game already talks to data only through repositories (`Assets/Scripts/Data/Repositories.cs`).
Today they are local; a backend only needs `Remote*Repository` classes implementing the same interfaces.

| Interface | Local today | Planned endpoint | Admin panel |
|---|---|---|---|
| `IMapRepository.List` | `LevelIO` files | `GET /maps?sort=new\|top&page=N` → `MapSummary[]` | moderate / feature / delete maps |
| `IMapRepository.Get` | `LevelIO.Load` | `GET /maps/{id}` → `LevelData` JSON | preview |
| `IMapRepository.Save` | `LevelIO.Save` | `POST /maps` / `PUT /maps/{id}` | — |
| `IMapRepository.Delete` | `LevelIO.Delete` | `DELETE /maps/{id}` (owner/admin) | yes |
| `IProfileRepository` | PlayerPrefs JSON | `GET/PUT /me` → `PlayerProfile` | ban / grant coins |
| `IConfigRepository.GetBotConfig` | `Resources/Config/bots.json` | `GET /config/bots` → `BotConfig` | edit bot names + persona mix |

Shapes: see the `[Serializable]` DTOs in `Repositories.cs` (`MapSummary`, `PlayerProfile`, `BotConfig`) and
`LevelData`/`BlockData` in `Assets/Scripts/LevelEditor/LevelData.cs` (versioned via `LevelData.version`).
All repository calls are callback-based so swapping in `UnityWebRequest` needs no caller changes.
