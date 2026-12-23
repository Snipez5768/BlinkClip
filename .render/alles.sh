#!/usr/bin/env bash
# rendert alle Bilder und Videos nach docs/media:  dotnet build -c Release && ./alles.sh
set -e
cd "$(dirname "$0")"
R=./bin/Release/net8.0-windows10.0.19041.0/render.exe; M=../docs/media; mkdir -p $M
bild() { $R png "buehne.html?still&s=$2" $3 1280 720 1.5 $M/$1.png; }
if [ "$1" != nur-film ]; then
  $R png tafel.html 0 1600 2020 1.25 $M/ueberblick.png
  bild cover intro 3; bild verlauf verlauf 4; bild suche suche 5; bild stapel stapel 3; bild stapel-insel stapel 8.3
  bild screenshot screenshot 3.45; bild editor editor 8.9; bild text text 3; bild breit ansichten 3; bild einstellungen ansichten 9.6
  $R webp auftakt 25 74 $M/auftakt.webp
  for s in suche stapel screenshot editor text ansichten; do $R webp $s 25 74 $M/$s.webp; done
fi
if [ "$1" != ohne-film ]; then
  $R mp4 film 60 1.5 16 $M/film.mp4
  for s in verlauf suche stapel screenshot editor text ansichten; do $R mp4 $s 30 1.5 12 $M/$s.mp4; done
fi
