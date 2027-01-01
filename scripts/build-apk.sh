#!/bin/bash
# Fresh Test Cricket Stage 2 APK build ($0, cloud). Two steps: Unity IL2CPP export,
# then Gradle assembleRelease (AGP prefab subprocess is sensitive to env pollution).
set -e
PIPE="$HOME/workspace/unity-cricket-pipeline"
PROJ="$HOME/workspace/test-cricket-fresh"
export UNITY_INSECURE_STORAGE=1
"$HOME/.local/bin/unity" license status >/dev/null 2>&1 \
  || "$HOME/.local/bin/unity" license activate --personal --accept-eula \
  || UNITY_NO_AUTH_BROKER=1 "$HOME/.local/bin/unity" license activate --personal --accept-eula
curl -s -x http://127.0.0.1:18080 -o /dev/null --max-time 10 https://dl.google.com/ || { nohup python3 "$PIPE/scripts/local_proxy.py" > /tmp/local-proxy.log 2>&1 & sleep 1; }
env -u http_proxy -u https_proxy -u HTTP_PROXY -u HTTPS_PROXY -u ALL_PROXY -u all_proxy \
  -u JDK_JAVA_OPTIONS -u JAVA_TOOL_OPTIONS UNITY_NO_AUTH_BROKER=1 UNITY_INSECURE_STORAGE=1 \
  GRADLE_USER_HOME="$PIPE/gradle-home" \
  "$HOME/Unity/Hub/Editor/6000.3.31f1/Editor/Unity" -batchmode -nographics -quit \
  -projectPath "$PROJ" -buildTarget Android \
  -executeMethod FreshCricket.Editor.BuildScript.BuildAndroid -logFile /tmp/fresh-unity-build.log || true
grep -E "FRESH_BUILD_RESULT|error CS" /tmp/fresh-unity-build.log | head -20 || true
# Java/Gradle cannot reliably reach dl.google.com through this VM's proxy, so seed
# the one AndroidX dependency Unity needs into a local Maven repo via curl and
# point the exported Gradle project at it first.
LM="/tmp/local-maven/androidx/games/games-frame-pacing/2.1.2"
mkdir -p "$LM"
for f in games-frame-pacing-2.1.2.pom games-frame-pacing-2.1.2.aar games-frame-pacing-2.1.2.module; do
  [ -s "$LM/$f" ] || curl -sL -o "$LM/$f" "https://dl.google.com/dl/android/maven2/androidx/games/games-frame-pacing/2.1.2/$f"
done
SETTINGS="$PROJ/Library/Bee/Android/Prj/IL2CPP/Gradle/settings.gradle"
grep -q "local-maven" "$SETTINGS" || sed -i "s|google()|maven { url = uri('/tmp/local-maven') }\n        google()|g" "$SETTINGS"
cd "$PROJ/Library/Bee/Android/Prj/IL2CPP/Gradle/launcher"
env -u http_proxy -u https_proxy -u HTTP_PROXY -u HTTPS_PROXY -u ALL_PROXY -u all_proxy \
  -u JDK_JAVA_OPTIONS -u JAVA_TOOL_OPTIONS GRADLE_USER_HOME="$PIPE/gradle-home" \
  "$HOME/Unity/Hub/Editor/6000.3.31f1/Editor/Data/PlaybackEngines/AndroidPlayer/OpenJDK/bin/java" \
  -Djava.net.preferIPv4Stack=true \
  -Djavax.net.ssl.trustStore="$PIPE/gradle-home/truststore.jks" -Djavax.net.ssl.trustStorePassword=changeit \
  -classpath "$HOME/Unity/Hub/Editor/6000.3.31f1/Editor/Data/PlaybackEngines/AndroidPlayer/Tools/gradle/lib/gradle-launcher-9.3.1.jar" \
  org.gradle.launcher.GradleMain "-Dorg.gradle.jvmargs=-Xmx2048m -Djava.net.preferIPv4Stack=true" \
  assembleRelease --offline --no-daemon
mkdir -p "$PROJ/Builds"
cp build/outputs/apk/release/launcher-release.apk "$PROJ/Builds/FreshTestCricket-Stage2-v0.2.0.apk"
echo "APK: $PROJ/Builds/FreshTestCricket-Stage2-v0.2.0.apk"
ls -la "$PROJ/Builds/FreshTestCricket-Stage2-v0.2.0.apk"
