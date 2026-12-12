# Hearthstone Hungary

Windows alkalmazás, ami a Hearthstone mellett fut, és feltölti a gyűjteményedet a
[Hearthstone Hungary](https://hearthstonehungary.hu) profilodba.

*Windows app that runs next to Hearthstone and uploads your collection to your
hearthstonehungary.hu profile. Primarily for Hungarian players.*

> A korábbi Hearthstone Deck Tracker plugin megszűnt: a Deck Tracker 2026. november 30-tól nem tölt be pluginokat.
> Az alkalmazáshoz nem kell a Deck Tracker.

## Telepítés

1. Töltsd le a telepítőt: **[HearthstoneHungary-Setup.exe](https://github.com/Phoenixy/Hearthstone_Card_Export/releases/latest/download/HearthstoneHungary-Setup.exe)**
2. Futtasd a fájlt, és kövesd a telepítő lépéseit (nem kér rendszergazdai jogot, a `%LocalAppData%\HearthstoneHungary` mappába települ, és a Start menüben is megjelenik).
   Ha az első indításkor a Windows figyelmeztet („A Windows megvédte a számítógépet”): *További információ → Futtatás mindenképp*.
   A figyelmeztetés azért jelenik meg, mert a program nincs digitálisan aláírva. A forráskód nyílt, és minden kiadást a GitHub
   fordít le ebből a repóból (lásd az *Actions* fület).

*(Hordozható, telepítés nélküli változat is elérhető a Release-eknél: `HearthstoneHungary.zip`.)*

## Használat

1. Az alkalmazásban kattints az **„Összekötés a HSHU profiloddal”** gombra.
2. A böngészőben megnyíló oldalon (ha kell, jelentkezz be) ellenőrizd, hogy ugyanaz a kód látszik, mint az alkalmazásban, és kattints az **Összekötés** gombra.
3. Kész. Amíg fut a Hearthstone, az alkalmazás 2 percenként kiolvassa a gyűjteményt, és ha változott
   (csomagbontás, craftolás, új lapok), feltölti. A „Feltöltés most” gombbal kézzel is feltöltheted.

**Pakli feltöltése:** az alkalmazás listázza a játékban használt paklijaidat (ehhez bekapcsolja a Hearthstone naplózását;
az első alkalommal indítsd újra a játékot, és indíts el egy meccset). A „Létrehozás az oldalon” gombbal a pakli egy kattintással
létrejön a profilodban, a „Megnyitás a pakli készítőben” gombbal előbb átnézheted és módosíthatod.

**Statisztika:** az alkalmazás a játék naplójából (Power.log) rögzíti a Ranked, Casual és aréna meccseid eredményét a paklival és
a két kaszttal együtt, és feltölti a profilodba (kikapcsolható). A Statisztika fülön játékmódra és időszakra szűrve látod a nyerési
arányodat, paklinként és ellenfél kasztonként táblázatban a mérleget (egy sorra kattintva a pakli bontását ellenfelenként, illetve
fordítva), a legutóbbi meccseket, havi összesítést az elért legjobb ranggal, és diagramon a rangod alakulását.

**Battlegrounds:** a Battlegrounds és a Battlegrounds Duos meccseidnél a hőst, a helyezést és a rating változását rögzíti. A Statisztika
fülön a Battlegrounds módot választva az első helyeidet, az átlagos helyezésedet, a top 4 arányodat, hősönként a mérleget és a helyezések
megoszlását látod; a profilodban külön Battlegrounds fül mutatja ugyanezt a rating alakulásával (alapból csak neked, nyilvánossá tehető).

**Rangok:** a rangsorolt meccseknél megjegyzi a rangodat a meccs előtt és után, a profilod Névjegy fülén pedig megjelenik a jelenlegi
rangod és a szezon csúcsa formátumonként (alapból csak neked, nyilvánossá tehető).

**Hírek:** ha új cikk jelenik meg a Hearthstone Hungary-n, tálcaértesítést kapsz (kikapcsolható).

Az ablak bezárásakor a program a tálcán fut tovább; kilépni a tálcaikon menüjéből lehet. Alapból a Windows-szal együtt indul
(a tálcára), ez kikapcsolható. Egy profilhoz legfeljebb 5 gép köthető össze (pl. asztali gép és laptop); ezeket a profilod Gyűjtemény fülén
látod, és bármikor leválaszthatod. Az eszköz tokenje titkosítva, csak a te Windows felhasználódnak olvashatóan van elmentve. Beállítások és napló: `%AppData%\HearthstoneHungary`.

## Automatikus frissítés

Az alkalmazás 6 óránként megnézi, van-e új kiadás ebben a repóban (GitHub Releases). Ha van, letölti, ellenőrzi
(ez az alkalmazás-e, jó-e a verziószám, fut-e 64 biten), és kicseréli a fájlokat. A régieket `.old` végűre nevezi át,
mert a futó programot nem lehet felülírni. Az új verzió az újraindítás után fut: ha épp nem fut a Hearthstone és az ablak
nincs nyitva, magától újraindul. Kikapcsolható az ablakban.

---

## Fejlesztés

Felépítés:
- `src/HearthstoneHungary`: az alkalmazás (WPF, .NET Framework 4.8, AnyCPU).
- `external/unityspy`: a Hearthstone memóriaolvasó forrása (Firestone, MIT), változtatás nélkül. Lásd [external/unityspy/SOURCE.md](external/unityspy/SOURCE.md).
- `src/UnitySpy`, `src/UnitySpy.HearthstoneLib`: a memóriaolvasó projektfájljai.
- [docs/API.md](docs/API.md): a hearthstonehungary.hu API leírása.

Fordítás: a GitHub Actions minden pull requestnél lefordítja, a kész `HearthstoneHungary.zip` a futás oldalán,
az *Artifacts* résznél letölthető. Helyben (Windows, .NET SDK vagy Visual Studio 2022):

    dotnet build src\HearthstoneHungary\HearthstoneHungary.csproj

Képernyőképek: a `HearthstoneHungary.exe --render-preview <mappa>` mintaadatokkal lerajzolja az ablak füleit világos és sötét
megjelenésben, és PNG-be menti. A GitHub Actions minden fordításnál lefuttatja, a képek a futás oldalán a `preview` nevű
artifactban vannak, így a felület változásai Windows nélkül is megnézhetők.

Fontos:
- **AnyCPU, Prefer32Bit nélkül.** A Hearthstone 64 bites, a memóriáját csak 64 bites folyamat tudja olvasni.
- Ha egy Hearthstone frissítés után nem olvasható a gyűjtemény, előbb a memóriaolvasót kell frissíteni:
  `powershell -ExecutionPolicy Bypass -File tools\update-unityspy.ps1` (a Firestone általában napokon belül javítja).
- A HSHU címek a `src/HearthstoneHungary/Core/HshuConfig.cs`-ben vannak.

## Új verzió kiadása

1. Emeld a verziót a `src/HearthstoneHungary/Properties/AssemblyInfo.cs`-ben (pl. `3.0.1.0`).
2. Írj egy `v3.0.1 - ...` bejegyzést a `CHANGELOG.md` elejére.
3. Commit + push a master ágra (vagy pull request, majd merge).

A GitHub Actions lefordítja, és létrehozza a `v3.0.1` Release-t a `HearthstoneHungary.zip`-pel és a CHANGELOG bejegyzéssel.
A felhasználóknál az alkalmazás 6 órán belül letölti.

## Adatvédelem

- **hearthstonehungary.hu:** az alkalmazás csak azután küld adatot, hogy összekötötted a Hearthstone Hungary profiloddal. Ekkor
  feltölti a gyűjteményedet, a lejátszott meccseket (mód, kasztok, eredmény, pakli kód), és ha rákattintasz, a kiválasztott paklit.
  Mindegyik kikapcsolható az alkalmazásban, az eszköz pedig bármikor leválasztható az alkalmazásban vagy a weboldalon.
  A hírértesítés ugyanennek az oldalnak a nyilvános cikklistáját olvassa.
- **GitHub:** az automatikus frissítés ennek a repónak a legújabb kiadását keresi (kikapcsolható).
- A Hearthstone memóriáját és naplófájljait csak a saját gépeden olvassa, máshová nem küldi el őket.

## Licenc

[MIT](LICENSE). A felhasznált külső könyvtárak licencei: [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).
