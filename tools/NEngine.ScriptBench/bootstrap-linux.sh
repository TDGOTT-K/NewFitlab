#!/usr/bin/env bash
# Run only inside a new, user-owned benchmark directory. No system installation.
set -euo pipefail
sdk_version=10.0.401
sdk_sha=51c8b999af9e8dd9998c9edc5944e19a90788862068acd38694e098889054ce8c23d4f0c5cccfa16bf187d044562359e5ee69a9f8ad0bbe913ba90311fbce25b
mkdir -p .tools/dotnet .cache/nuget
curl -fSL --retry 3 -o .tools/sdk.tar.gz \
  "https://builds.dotnet.microsoft.com/dotnet/Sdk/$sdk_version/dotnet-sdk-$sdk_version-linux-x64.tar.gz"
printf '%s  %s\n' "$sdk_sha" .tools/sdk.tar.gz | sha512sum -c -
tar -xzf .tools/sdk.tar.gz -C .tools/dotnet
export DOTNET_ROOT="$PWD/.tools/dotnet"
export DOTNET_CLI_HOME="$PWD/.tools/cli"
export NUGET_PACKAGES="$PWD/.cache/nuget"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
"$DOTNET_ROOT/dotnet" --version
"$DOTNET_ROOT/dotnet" run --project tools/NEngine.ScriptBench -c Release -- --native-probe
