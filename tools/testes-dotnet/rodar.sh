#!/bin/bash
# Roda os testes EditMode do Core fora da Unity (sessão na nuvem, Linux ou Mac com .NET 8).
# Compila Assets/Scripts/Core + Assets/Tests/EditMode com NUnit e um shim mínimo da UnityEngine
# (JsonUtility via Newtonsoft, Application.dataPath, ColorUtility). Não substitui o Test Runner da Unity.
# Uso: tools/testes-dotnet/rodar.sh [--filter "FullyQualifiedName~NomeDoTeste"]
set -e
AQUI="$(cd "$(dirname "$0")" && pwd)"
export ARENA_ROOT="$(cd "$AQUI/../.." && pwd)"
cd "$AQUI/tests"
dotnet build -nologo -v q 2>&1 | grep -E " error |Build succeeded" | sort -u
dotnet test --no-build "$@" 2>&1 | grep -vE "^\s+at |VSTEST"
