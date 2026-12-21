# Release build

A headless build method per game (`<Game>.EditorTools.Build.AndroidBuild.Run`), same shape as Piece of Peace's `AndroidBuild`.

```
Unity.exe -batchmode -quit -buildTarget Android -projectPath <unity> -executeMethod <Game>.EditorTools.Build.AndroidBuild.Run -out <path>.aab -release -logFile build.log
```

| Argument | Meaning |
| --- | --- |
| `-out` | `.apk` → APK, `.aab` → App Bundle |
| `-release` | no Development Build, release keystore, Amplitude prod key |
| `-versionCode N` | overrides the bundle version code; default: current + 1 |

## Signing

- Keystore path, alias and passwords come from env vars `<GAME>_KEYSTORE`, `<GAME>_KEYSTORE_PASS`, `<GAME>_KEY_ALIAS`, `<GAME>_KEY_PASS`; never in `ProjectSettings.asset` or the repo. A release build without them fails.
- Play App Signing on: our keystore is the upload key; Google holds the app signing key. Lose the upload key → reset it through Play support, the app survives.
- Create it once:

```
keytool -genkeypair -v -keystore <game>-upload.keystore -alias upload -keyalg RSA -keysize 2048 -validity 10000
```

## Player settings to check

| Setting | Value |
| --- | --- |
| Scripting backend | IL2CPP, ARM64 only (ARMv7 optional) |
| Target API level | the current Play requirement (API 35 since 2025-08-31; it rises every August) |
| Minimum API level | 24+ (AdMob and Firebase floor) |
| 16 KB page size | supported by Unity 6; required for new apps targeting Android 15+ |
| Version | `bundleVersion` semantic, `versionCode` strictly increasing |
| Symbols | Create symbols.zip = Public (Crashlytics, Play vitals) |
| iOS | Team ID, automatic signing, `NSUserTrackingUsageDescription`, AdMob app id, `SKAdNetworkItems` (the AdMob plugin adds them) |

## Gotchas

- Spaces in the project path break Gradle with EDM4U's local Firebase repo: PoP's `GradlePathEscaper` (`IPostGenerateGradleAndroidProject`) patches `settings.gradle`.
- Batch mode cannot run while the project is open in the Editor.
- Pass `-buildTarget Android` to a batch build. A platform switch inside the build method still builds with the code compiled for the old platform.
- EDM4U in batch mode: call `PlayServicesResolver.ResolveSync(true)` before the build, or the Gradle templates miss the SDKs.
- The Firebase editor code writes `Firebase.Editor.*.resources` into the folder Unity was started from, and Crashlytics makes `Assets/Plugins/Android/FirebaseCrashlytics.androidlib` on every build: ignore both in git.
- Check a release AAB without the real key: sign it with a throwaway key, turn it into a universal APK with the `bundletool` jar from Unity's Android module and install it on an emulator.
- A release build must fail on an empty ad or analytics id, with a flag for the first internal upload. A warning in the log gets lost.
- SRDebugger keyboard shortcuts work in a release build even when the tap trigger is off: set `SRDebugger.Settings.Instance.IsEnabled = false` for the build.
- iOS builds need a Mac with Xcode; the Unity build produces the Xcode project, CocoaPods resolves the SDKs.
