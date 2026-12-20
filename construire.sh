#!/bin/sh
# Compile le jeu avec Mono (mcs) contre les assemblys de référence de .NET Framework 4.8,
# pour n'utiliser que des fonctions présentes sous Windows.
set -e
A=/usr/lib/mono/4.8-api
mkdir -p build
mcs -nologo -optimize -codepage:65001 -target:winexe -nostdlib -noconfig \
  -r:$A/mscorlib.dll -r:$A/System.dll -r:$A/System.Core.dll -r:$A/System.Drawing.dll -r:$A/System.Windows.Forms.dll \
  -out:"build/EchecésDames.exe" source/*.cs
