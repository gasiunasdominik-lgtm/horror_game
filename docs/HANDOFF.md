# HANDOFF

Přepisuje `/end`. Krátké. Historie je v gitu.

## Stav
M2 rozpracované (6. 12. 2026): hotovo T-039–T-041, T-044, T-048 (plynulé přechody, kulisy pater), T-049 (úvod, čísla pater, nápovědy), T-050 (příběh k zápletce + myšlenky), T-052 (hasič slyšet o patro vedle, požární dveře), tma + světlo u kamery (D-069). 145 EditMode testů zelených. `main` pushnutý.

## Hotovo v této session
- T-020–T-023: hasič (stavy, smysly, hledání skrýší), zvuk, skrýše skříň/stůl, okna s čerstvým vzduchem, víc spínačů.
- T-024: 3 patra, dvouramenné schodiště, výměna patra na mezipodestě, hasič následuje. Výtah mimo provoz, vchod v přízemí.
- T-025: sousedka s dortem (zkratka, nebo past u zdroje CO).
- T-026: konce 1/2/3, obrazovka konce (Enter nový dům, R stejný dům), F10 náhled, `round_end` v logu.
- T-027: kolo začíná ze tmy s větou o cíli, restart se stejným/novým seedem.
- T-030: SSAO a nepoužívané kopie textur vypnuty (D-048), 50 → 134 FPS.
- Rozhodnutí D-032 až D-048.

## Rozpracováno
- nic

## Další krok
1. Claude: T-053 tempo (D-064: sprint vyčerpá dech a zrychlí CO, cesta přes víc pater, zamčené dveře), T-054 angličtina (D-067), T-051 viditelní sousedé, T-042 art pass (Blender/CC0), T-043 audio, T-045 skrytý konec, T-047 měření na čistém stroji + tag m2.
2. Dominik: zahrát `Builds/Dev/VchodC.exe`, FEEL; R-004 termíny zkouškového; potvrdit jazyk/dějiště (D-067).

## Otevřené otázky (s výchozími odpověďmi)
- Q: Hasič startuje v nejhlubší buňce patra hráče. Když hráč hned rozsvítí, může ho chytit do ~10 s. Výchozí: nechat a rozhodnout podle playtestu #2.
- Q: Aktualizovat Unity CLI? Výchozí: ano, při příští session.

## Poznámky
- Scéna: `Assets/_Project/Scenes/Game.unity`. Zapojení generuje `GameSceneBuilder.BuildAll()` (mimo Play Mode).
- Ladění bez kódu: `Assets/_Project/Data/`.
- Benchmark: `Builds/Dev/VchodC.exe -seed 4242 -perf 30 -screen-width 1920 -screen-height 1080 -screen-fullscreen 1`. Před měřením ověř, že stroj není přiškrcený (CPU výkon > 100 %).
- Profiler přes CLI: `diagnostics profiler_record` → `profiler_session` → `profiler_summary`/`profiler_markers`. Záznamy v `Profiling/` (ignorováno gitem).
- Prostředí: Claude ve WSL, Unity CLI = `unity.exe`, cesty `C:\...`.
