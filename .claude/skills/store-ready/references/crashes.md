# Crash reporting

Firebase Crashlytics, same version as Firebase App.

| Step | |
| --- | --- |
| Install | `com.google.firebase.crashlytics-<ver>.tgz` next to the other Firebase tgz, `file:` reference in the manifest |
| Init | after `FirebaseApp.CheckAndFixDependenciesAsync` succeeds; `Crashlytics.IsCrashlyticsCollectionEnabled` follows analytics consent |
| Context | `Crashlytics.SetCustomKey` for level / scene; `Crashlytics.Log` for breadcrumbs, no PII |
| Symbols | IL2CPP: upload with the Firebase CLI `crashlytics:symbols:upload` from the build's symbols zip (Unity: Create symbols.zip = Public) |
| Test | debug console button → `throw` on the main thread and a native crash; check the console within 5 minutes |

## Gotchas

- Unity logs `Debug.LogException` as non-fatal; uncaught exceptions are non-fatal too unless `Crashlytics.ReportUncaughtExceptionsAsFatal` is set.
- Release builds only matter: keep collection off in the Editor.
