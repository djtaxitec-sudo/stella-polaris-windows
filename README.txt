STELLA POLARIS – WINDOWS-APP  1.0.1
===================================

Neu in 1.0.1: dunkle, dünne Scrollbalken statt der weißen Standardleisten.

Was das ist
-----------
Ein Fenster für Windows 10/11, das die Stella-Oberfläche vom Pi anzeigt
(wie die Android-App). Die Oberfläche selbst kommt weiter vom Pi.
Ergebnis nach dem Bauen: EINE Datei, StellaPolaris.exe (ca. 150 MB,
nichts zu installieren, einfach doppelklicken).

Was sie kann
------------
- Startet im Vollbild ohne Leiste. F11 schaltet Vollbild um, Alt+F4 beendet.
- Findet den Pi selbst: gespeicherte Adresse, Hotspot (10.42.0.1),
  stellaastro.local, sonst durchsucht sie dein Netz (Port 8080).
- Offline-Bildschirm mit Logo und der Dauer "ohne Verbindung seit ...".
  Sie sucht automatisch weiter (alle 15 s schnell, ca. alle 2 min im ganzen Netz).
- Menü mit F10 oder Strg+M (öffnet oben links): Neu laden, Pi suchen,
  Adresse ändern, Vollbild, Alarm testen, Ton aus, letzte Meldungen,
  Alarmton an/aus, Start im Vollbild an/aus. Dort steht auch die Version
  der App und des Pi.
- Alarme von Stella: Windows-Benachrichtigung, Fenster blinkt in der
  Taskleiste, Signalton (bis zu 12 mal, "Ton aus" im Menü oder Klick auf die
  Benachrichtigung stoppt ihn). Solange die App läuft, auch im Hintergrund
  oder minimiert.
- Einstellungen liegen in %LOCALAPPDATA%\StellaPolaris\settings.json.

Ehrliche Grenzen
----------------
- Diese App wurde ohne Windows geschrieben und ist NICHT getestet. Beim ersten
  Bauen kann ein Fehler auftreten. Dann den Fehlertext aus GitHub-Actions
  schicken, ich behebe ihn.
- Alarme gibt es nur, solange die App läuft (kein Windows-Dienst).
  Keine Ruhezeiten wie in der Android-App.
- Ob "stellaastro.local" auf deinem PC aufgelöst wird, ist ungeprüft. Sonst
  über "Adresse ändern" die IP eintragen (z. B. 192.168.178.59).
- Kein eigenes Programm-Symbol; in der Taskleiste erscheint das Standardsymbol.
- Die Datei ist nicht digital signiert: Windows SmartScreen warnt beim ersten
  Start ("Der Computer wurde durch Windows geschützt"). Dann auf
  "Weitere Informationen" und "Trotzdem ausführen" klicken.
- Voraussetzung: "Microsoft Edge WebView2 Runtime". Auf Windows 11 und
  aktuellem Windows 10 ist sie schon da. Wenn nicht, meldet die App das.

So baust du die exe (einmalig, wie bei der Android-App)
--------------------------------------------------------
1. Auf GitHub ein neues PRIVATES Repository anlegen:
   https://github.com/new  -> Name z. B. stella-polaris-windows -> Private -> Create.
2. Den Inhalt dieses Ordners hochladen (nicht die zip selbst, sondern
   die entpackten Dateien, auch den Ordner ".github"):
   https://github.com/djtaxitec-sudo/stella-polaris-windows/upload/main
   Dateien/Ordner hineinziehen -> unten "Commit changes".
   (Falls "main" nicht gefunden wird: im neuen leeren Repository den Link
   "uploading an existing file" anklicken.)
3. Oben auf "Actions" klicken. Der Lauf "Windows-App bauen" startet von selbst
   (sonst links "Windows-App bauen" -> "Run workflow"). Dauer ca. 3-5 Minuten.
4. Ist der Lauf grün: auf den Lauf klicken, unten bei "Artifacts"
   "stella-polaris-windows" herunterladen, die zip entpacken ->
   StellaPolaris.exe. Das ist die fertige Datei.
5. Doppelklick. Bei der ersten Warnung siehe oben.

Rot statt grün? Auf den Lauf klicken, den roten Schritt aufklappen und den
Text darin kopieren oder fotografieren.

Technik (für später)
--------------------
.NET 8, Windows Forms, WebView2. Build:
dotnet publish StellaPolaris.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
Der Pi-Teil (Adresssuche, /api/app/status) entspricht der Android-App.
