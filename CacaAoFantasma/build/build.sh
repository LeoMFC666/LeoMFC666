#!/usr/bin/env bash
# Uso: build/build.sh   (precisa de .NET SDK 10 e runtime 6; acesso a nuget.org, nuget.bepinex.dev e raw.githubusercontent.com)
# Gera dist/CacaAoFantasma.dll para o FusionCore (Android) e roda todos os testes.
set -euo pipefail
cd "$(dirname "$0")/.."
mkdir -p dist
build/fetch-fusioncore.sh                     # BepInEx Fusion real (do APK do FusionCore)
build/gen-interop.sh                          # interop do Among Us com o Il2CppInterop do FusionCore
dotnet test tests/CacaAoFantasma.Tests -c Release 2>&1 | tee build/test.log            # lógica (net6.0 e net10.0)
dotnet build src/Plugin -c Release -o .fusioncore/out -nologo 2>&1 | tee build/build.log
dotnet test tests/CacaAoFantasma.FusionCompatTests -c Release 2>&1 | tee -a build/test.log  # compatibilidade FusionCore
test -s .fusioncore/out/CacaAoFantasma.dll
cp .fusioncore/out/CacaAoFantasma.dll dist/CacaAoFantasma.dll
echo "OK: dist/CacaAoFantasma.dll"
