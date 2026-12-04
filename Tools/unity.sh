#!/bin/sh
# usage: unity.sh <executeMethod> <logname> [buildTarget]
CDPATH= cd "$(dirname "$0")/.." || exit 1
mkdir -p QA
"/c/Program Files/Unity/Hub/Editor/6000.3.13f1/Editor/Unity.exe" -batchmode -quit -projectPath BlackGate -buildTarget "${3:-Win64}" -executeMethod "$1" -logFile "QA/$2.log"
echo "EXIT $?" >> "QA/$2.log"
grep -n "error CS\|Shader error\|LOOKDEV\|BLACK GATE\|Exception:\|EXIT \|rror:.*BlackGate\|GATE " "QA/$2.log" | grep -v "Licensing" | cut -c1-260 | tail -60
