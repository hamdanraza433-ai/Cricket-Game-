#!/bin/bash
# TEST CRICKET free cloud APK build ($0). Two steps because AGP prefab subprocess
# fails when JDK_JAVA_OPTIONS note pollutes its stderr, while the Gradle client
# needs IPv4 to reach its daemon. Step 1 Unity (IL2CPP + export), step 2 Gradle
# assembleRelease with IPv4/truststore on the java command line, no env options.
set -e
PIPE="$HOME/workspace/unity-cricket-pipeline"
PROJ="$HOME/workspace/test-cricket"
export UNITY_INSECURE_STORAGE=1
# License may need the auth broker or not depending on VM state; try both.
"$HOME/.local/bin/unity" license status >/dev/null 2>&1 \
  || "$HOME/.local/bin/unity" license activate --personal --accept-eula \
  || UNITY_NO_AUTH_BROKER=1 "$HOME/.local/bin/unity" license activate --personal --accept-eula
curl -s -x http://127.0.0.1:18080 -o /dev/null --max-time 10 https://dl.google.com/ || { nohup python3 "$PIPE/scripts/local_proxy.py" > /tmp/local-proxy.log 2>&1 & sleep 1; }
# Step 1: Unity build (may fail only at its internal Gradle step; IL2CPP/export still complete)
env -u http_proxy -u https_proxy -u HTTP_PROXY -u HTTPS_PROXY -u ALL_PROXY -u all_proxy \
  -u JDK_JAVA_OPTIONS -u JAVA_TOOL_OPTIONS UNITY_NO_AUTH_BROKER=1 UNITY_INSECURE_STORAGE=1 \
  GRADLE_USER_HOME="$PIPE/gradle-home" \
  "$HOME/Unity/Hub/Editor/6000.3.31f1/Editor/Unity" -batchmode -nographics -quit \
  -projectPath "$PROJ" -buildTarget Android \
  -executeMethod TestCricket.Editor.BuildScript.BuildAndroid -logFile /tmp/tc-unity-build.log || true
# Step 2: Gradle assemble from exported project
cd "$PROJ/Library/Bee/Android/Prj/IL2CPP/Gradle/launcher"
env -u http_proxy -u https_proxy -u HTTP_PROXY -u HTTPS_PROXY -u ALL_PROXY -u all_proxy \
  -u JDK_JAVA_OPTIONS -u JAVA_TOOL_OPTIONS GRADLE_USER_HOME="$PIPE/gradle-home" \
  "$HOME/Unity/Hub/Editor/6000.3.31f1/Editor/Data/PlaybackEngines/AndroidPlayer/OpenJDK/bin/java" \
  -Djava.net.preferIPv4Stack=true \
  -Djavax.net.ssl.trustStore="$PIPE/gradle-home/truststore.jks" -Djavax.net.ssl.trustStorePassword=changeit \
  -classpath "$HOME/Unity/Hub/Editor/6000.3.31f1/Editor/Data/PlaybackEngines/AndroidPlayer/Tools/gradle/lib/gradle-launcher-9.3.1.jar" \
  org.gradle.launcher.GradleMain "-Dorg.gradle.jvmargs=-Xmx2048m -Djava.net.preferIPv4Stack=true" \
  assembleRelease --no-daemon
cp build/outputs/apk/release/launcher-release.apk "$PROJ/TestCricket-Phase1.apk"
cp build/outputs/apk/release/launcher-release.apk "$PROJ/TestCricket-v3.2.0.apk"
echo "APK: $PROJ/TestCricket-Phase1.apk"
