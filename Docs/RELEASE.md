# Release guide: Android / Google Play

## 1. Build

```bash
./run_tests.sh   # must pass: 210 test cases
./build_apk.sh   # Builds/Android/ArmyGrowth.apk: sideload/test build (debug-signed unless a key is set)
./build_aab.sh   # Builds/Android/ArmyGrowth.aab: Google Play upload (needs your upload key)
```

| Setting | Value |
|---|---|
| Package | `com.baniantreee.armygrowth` |
| Version | 1.0.0, version code 1 (`ProjectSetup.VersionCode`; increase it for every upload) |
| Target SDK | Auto (newest installed) |
| Architectures | ARM64 + ARMv7 |
| Scripting backend | IL2CPP |
| Stripping | Engine code stripped, managed stripping Low |
| Orientation | Portrait only |
| Display | Full screen behind the notch; UI respects the safe area |
| Ads | `GameConfig.AdsEnabled = false` |

## 2. Create your upload key (once; you do this and keep the passwords)

```bash
keytool -genkeypair -v -keystore ~/keys/armygrowth-upload.keystore -alias armygrowth -keyalg RSA -keysize 2048 -validity 10000
```

Back up the keystore and both passwords. Never commit them (`.gitignore` excludes `*.keystore` and `*.jks`). Keep the keystore outside any folder that gets cleared.

## 3. Sign and build the bundle

```bash
export AG_KEYSTORE=~/keys/armygrowth-upload.keystore
export AG_KEY_ALIAS=armygrowth
export AG_KEYSTORE_PASS='…'   # typed by you, in your own terminal
export AG_KEY_PASS='…'
./build_aab.sh
```

The build log says `Signing with release key 'armygrowth'`. Without the variables it warns that it used the debug key.

## 4. Play Console

1. Create the app: Free, **contains no ads**.
2. Turn on **Play App Signing**, and upload the AAB to **Internal testing** first.
3. Fill in the store listing from `STORE_LISTING.md`: icon, screenshots, feature graphic.
4. Data safety: "No data collected". Privacy policy: host `PRIVACY.md` (for example on baniantreee.com) and add a support e-mail.
5. Content rating questionnaire: cartoon violence; no user interaction, gambling or location.
6. Premium skins: either implement the Google Play Billing `IStoreService` adapter and create the two managed products, or remove the skins before production.
7. After internal testing passes the device checklist in `TESTING.md`, promote to closed testing, then production.

## 5. Store screenshots

Build the Mac dev player (`ProjectSetup.BuildMacCommandLine`), then:

```bash
"Builds/Mac/ArmyGrowth.app/Contents/MacOS/Army Growth" -screen-width 540 -screen-height 960 -screen-fullscreen 0 \
  -ag-slot shots -ag-level 22 -ag-autoplay -ag-levels 1 -ag-shots "$PWD/Exports/StoreScreenshots" -ag-shot-scale 2 -ag-quit
```

Use absolute paths: the Mac player resolves relative paths from `Builds/Mac`. This writes 1080×1920 PNGs. Pick 4–8: menu, gates, combat, boss, victory.
