# BUGS

Severity: S1 pád/nehratelné · S2 rozbité jádro · S3 kosmetika/okrajové · S4 nápad (patří do TASKS).
Stavy: `OPEN` · `REPRO` (reprodukováno) · `NOREPRO` · `FIXED` (čeká na ověření Dominikem) · `VERIFIED`.

## Šablona
```
### B-nnn — krátký název
- Severity: S?
- Stav: OPEN
- Kdy/kde: build, milník, složka v BugReports/ (pokud je)
- Seed: ...
- Kroky: 1) ... 2) ...
- Očekáváno: ...
- Skutečnost: ...
- Příčina: (doplní Claude)
- Oprava: commit, test nebo bod v regresním seznamu
```

## Záznamy

### B-001 — Spínač světla nejde zapnout
- Severity: S2
- Stav: VERIFIED (21. 11. 2026)
- Kdy/kde: m0, playtest #1 (T-010), Editor
- Seed: libovolný
- Kroky: 1) Play 2) najít spínač ve tmě 3) E
- Očekáváno: spínač ve tmě svítí, E rozsvítí chodbu
- Skutečnost: spínač je ve tmě neviditelný, hráč ho nenajde
- Příčina: URP Lit materiál vytvořený kódem ztratil klíčové slovo `_EMISSION`, takže spínač, žárovky ani okna nesvítily. Raycast a E fungovaly (ověřeno).
- Oprava: svítící materiály (`M_LightButton`, `M_LampOn`, `M_WindowNight`) přes Unlit shader s HDR barvou; větší kolizní box spínače (0,45 × 0,5 m); dosah interakce 2,2 → 2,6 m. Test `GreyboxMaterialTests`.

### B-002 — Bez světla příliš velká tma
- Severity: S3
- Stav: VERIFIED (21. 11. 2026)
- Kdy/kde: m0, playtest #1 (T-010)
- Kroky: 1) Play, nerozsvěcet
- Očekáváno: hůř se orientuješ, ale chodba je čitelná (GDD)
- Skutečnost: skoro černý obraz
- Příčina: ambient 0,05 + tonemapping ACES a kontrast potlačily tmavé tóny
- Oprava: ambient 0,05 → 0,20 (modravý), okna slabě svítí. Bod v regresním seznamu `TESTING.md`.


### B-003 — Nejde přejít o patro níž
- Severity: S2
- Stav: VERIFIED (6. 12. 2026, hlášení `2026-12-06_15-35-59` na 9556acb: „dokážu jít nahoru i dolů“). Šipky ne (Dominik).
- Kdy/kde: Dev build 1c39b3a a d3e8a36 (6. 12. 2026), `Builds/Dev/BugReports/2026-12-06_14-28-02`, `…_14-28-38`, `…_14-52-50`. Poznámky: „Nemohu projít do nižšího patra“, „nevidím další podlaží“, „Přejít dolů pořád nejde“.
- Seed: 498839 (layout 376F044D, přeskládání 1) a 179090 (2EE618FC, přeskládání 1). Ve všech třech hlášeních: 1. patro, světlo zhaslé, hasič na 2. patře, hráč na **západním rameni** (x −0,7 až −1,4, y ≈ 1,05), tedy na schodech, které vedou **nahoru**.
- Kroky: 1) 1. patro, zhasnuto 2) jít ke schodišti a chtít dolů
- Očekáváno: po schodech dolů do přízemí.
- Skutečnost: hráč se do přízemí nedostal.
- Ověření (main 9556acb, Editor): ze středu první buňky chodby v 1. patře na horní konec východního ramene a po něm dolů → na mezipodestě se patro přepne na přízemí (y −1,33 → +1,39). Stejně přímo z horního konce ramene. Kód přechodu funguje.
- Příčina (hypotéza, neověřená): ve tmě nejsou ramena rozlišitelná a obě začínají u chodby vedle sebe. Levé (západní) vede nahoru, pravé (východní) dolů. Hlášení z buildů před kulisami pater (37ac2f7), kdy nebylo vidět, kam rameno vede.
- Oprava: žádná změna kódu. Bod v regresním seznamu `TESTING.md`. Pokud se potvrdí, že jde o čitelnost: šipky „↑ 2 / ↓ P“ namalované u ramen (návrh, čeká na Dominika).

### B-004 — Schodiště nevypadá jako skutečné
- Severity: S3
- Stav: OPEN → řeší T-042 (art pass)
- Kdy/kde: Dev build 9556acb, `Builds/Dev/BugReports/2026-12-06_15-35-59`, seed 196749, přízemí.
- Kroky: 1) přízemí, stát u schodů a dívat se k nim
- Očekáváno: panelákové schodiště, které působí skutečně.
- Skutečnost: „je vidět takový blok nebo ty schody vedle, což by neodpovídalo realitě, udělej o něco větší to schodiště nebo ho předělej“. V přízemí je na místě ramene dolů plochý blok a dělicí stěna mezi rameny vypadá jako samostatný sloup.
- Příčina: schodiště je šedý greybox v jedné buňce 4 × 4 m (ramena 1,7 m, 8 stupňů). Přízemí nemá rameno dolů (sklep), tak je tam jen podlaha.
- Oprava: v T-042. Realistické rozměry (širší ramena, delší rameno, zábradlí místo plné stěny) a v přízemí zamčené schody do sklepa.

### B-005 — Dveře vedou do zdi bez bytu
- Severity: S3
- Stav: FIXED
- Kdy/kde: Dev build 9556acb, `Builds/Dev/BugReports/2026-12-06_15-35-59` (stejná poznámka).
- Kroky: 1) projít chodby, podívat se, co je za dveřmi bytů
- Očekáváno: za dveřmi je místo na byt.
- Skutečnost: dveře, okno nebo výtah na zdi, za kterou je hned další chodba.
- Příčina: generátor dával dveře, okna, výtah i požární dveře na libovolnou zavřenou zeď a chodby mohly růst do míst za nimi.
- Oprava: prvek jen na zeď s volným čtvercem za ní a ten čtverec je rezervovaný (byt, ulice, šachta), chodba do něj neroste. Validátor to hlídá. Test `B005_DoorsWindowsAndLiftAlwaysHaveSpaceBehind` (200 seedů × 2). Požární dveře mohou být o buňku blíž ke schodům (test povoluje −2).

