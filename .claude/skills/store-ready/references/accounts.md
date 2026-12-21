# Accounts (Google Play Games sign-in)

**`AccountController` signs the player in with the platform identity: silently on launch, manually from a button. Game code sees only `State`, `PlayerId`, `DisplayName`; the SDK hides behind `IAccountPlatform`.** Sign-in alone moves no data; cloud save and leaderboards build on it later.

## Shape

| Type | Role |
| --- | --- |
| `IAccountPlatform` | `IsAvailable`, `SignsInOnLaunch`, `SignIn(silent, done)` |
| `PlayGamesAccountPlatform` | Android, compiled only under `PLAY_GAMES`: `PlayGamesPlatform.Activate`, `Authenticate` (silent) / `ManuallyAuthenticate` (button) |
| `SimulatedAccountPlatform` | Editor: succeeds after a short delay with a fake player |
| `NoAccountPlatform` | everywhere else; the button hides |
| `AccountController` | `Guest → SigningIn → SignedIn`; drops answers of an abandoned attempt; `Finished` (silent flag + result) for analytics |
| `AccountAnalyticsController` | `accountSignedIn` (`isSilent`), `accountSignInFailed` (manual only), user property `signedIn` |

## Setup owned by the generator

Never run the plugin's Setup window. The game's services generator reads the Games app id from a config asset and:

1. writes it into `Assets/GooglePlayGames/Resources/PlayGamesSettings.asset` (`PlayGamesSettings.AppId`; the old `GPGSProjectSettings` is deprecated in 2.3.0);
2. generates `Assets/Plugins/Android/GooglePlayGamesManifest.androidlib` (`GPGSUtil.GenerateAndroidManifest`, APP_ID meta-data) plus `project.properties`;
3. adds `PLAY_GAMES` to the Android scripting defines.

An empty id deletes the manifest and removes the define, so a build without a Games project never calls the SDK.

## Install

Google Play Games plugin for Unity 2.3.0, unpacked into `Assets/GooglePlayGames/com.google.play.games` **without** its bundled External Dependency Manager (EDM comes from UPM). EDM pulls `play-services-games-v2` and `play-services-nearby` into the gradle templates.

## Play Console (human)

Play Console → Grow → Play Games Services → Setup and management → Configuration: create the Games project, OAuth consent screen, an Android credential with the package name and the **SHA-1 of both the Play app signing key and the upload key** (Setup → App signing), add testers, publish the configuration. Hand back the numeric Games app id.

## Data safety

Answers with sign-in shipped (external login Yes, User IDs collected) are in the `google-play` skill: [app-content.md](../../google-play/references/app-content.md).

## Gotchas

- The plugin's `GPGSUpgrader` (`[InitializeOnLoad]`) regenerates the manifest with an **empty APP_ID** whenever it is missing. Patch it to skip generation while the app id is empty (Vampire Empire does), or every build ships a broken Games manifest.
- `SignInStatus.Canceled` on the manual path usually means a missing SHA-1 credential or an unpublished PGS config, not the player.
- Silent sign-in failing is normal (first launch, no Play Games app): never show an error for it.
- Test from an internal-testing install signed by Play, not a side-loaded debug APK: the debug key's SHA-1 is not in the credentials unless added.
- Play Games Sidekick needs no code for AAB releases (Play Console toggle).
