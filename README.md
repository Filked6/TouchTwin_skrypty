# TouchTwin - skrypty
Repozytorium poświęcone skryptom do aplikacji TouchTwin - pracy inżynierskiej.

Wszystkie pliki znajdujące się w repozytorium to tylko i wyłącznie skrypty, z których korzysta aplikacja TouchTwin.

## Opis skryptów

### Wczytywanie modelu i georeferencja
- **ChangeFile.cs** - główny skrypt panelu administratora. Tworzy listę modeli (folder `StreamingAssets/Modele3D` i historia zapisana w PlayerPrefs), wczytuje wybrany model pojedynczy lub wielomodelowy, ustawia georeferencję, a następnie uruchamia wyznaczanie obrysu i granic ruchu.
- **TilesetJsonParser.cs** - odczytuje pliki `tileset.json`: wyszukuje pod-tilesety w pliku nadrzędnym modelu wielomodelowego oraz środek modelu potrzebny do ustawienia początku układu współrzędnych.
- **CesiumLocalLoader.cs** - przy uruchomieniu aplikacji ustawia w komponencie Cesium3DTileset ścieżkę do modelu domyślnego z folderu `StreamingAssets`.
- **CesiumOriginShiftSetup.cs** - konfiguruje komponent CesiumOriginShift na kamerze i włącza go dopiero po zakończeniu wczytywania modelu.
- **BoundaryManager.cs** - wyznacza prostopadłościan ograniczający ruch kamery (obrys modelu z marginesem) oraz najniższy punkt modelu.
- **FileBrowser.cs** - otwiera systemowe okno wyboru pliku `tileset.json` (Windows) i przekazuje wybraną ścieżkę do ChangeFile.

### Wycinanie podkładu Google
- **CutModelToPolygon.cs** - pobiera punkty z wczytanych kafli modelu (z zagęszczeniem siatki), rzutuje je na płaszczyznę poziomą i wyznacza obrys modelu metodą siatki z lokalnymi otoczkami alpha shape.
- **CesiumPolygonGenerator.cs** - zamienia wyznaczone wielokąty na obiekty CesiumCartographicPolygon i dodaje je do CesiumPolygonRasterOverlay, dzięki czemu podkład Google Photorealistic 3D Tiles jest wycinany pod modelem.

### Kamera i sterowanie
- **SimpleCameraController.cs** - swobodny ruch kamery z klawiatury, myszy i wirtualnego joysticka, ograniczony do granic wyznaczonych przez BoundaryManager.
- **AutoOrbitCamera.cs** - kamera krążąca wokół modelu w menu; odległość, nachylenie, wysokość i prędkość obrotu ustawiane są w panelu administratora.
- **RightZoneController.cs** - obsługa prawej części ekranu w trybie joysticka: rozglądanie się, przybliżanie dwoma palcami, wybór modelu dotknięciem i tryb orbitowania.
- **FullscreenGestureController.cs** - sterowanie gestami na całym ekranie: jeden palec – rozglądanie się, dwa palce – przybliżanie i zmiana wysokości, trzy do pięciu palców – przesuwanie.
- **FloatingJoystick.cs** - wirtualny joystick pojawiający się w miejscu dotknięcia, zwracający kierunek i siłę wychylenia z uwzględnieniem martwej strefy.
- **CameraFocus.cs** - funkcja powrotu do budynku: płynnie ustawia kamerę na najbliższy model z odległością i nachyleniem takimi jak w kamerze krążącej w menu.
- **ControlModeManager.cs** - zapamiętuje tryb sterowania (joystick lub gesty) wybrany z listy rozwijanej.
- **GestureCanvasToggle.cs** - włącza lub wyłącza interfejs i kontroler gestów zgodnie z wybranym trybem sterowania.
- **GameManager.cs** - przełącza elementy interfejsu joysticka i gestów oraz obsługuje powrót ze sceny eksploracji do menu.

### Funkcje interaktywne
- **DistanceMeasurementTool.cs** - pomiar odległości między dwoma punktami wskazanymi na modelu podwójnym dotknięciem; wyświetla znaczniki, linię i wynik w metrach.
- **HeightMeasurementTool.cs** - pomiar wysokości wskazanego punktu modelu względem jego najniższego punktu.
- **SimpleSunController.cs** - symulacja pory dnia: położenie i natężenie światła słońca i księżyca zależne od suwaka czasu, godziny wschodu i zachodu zależne od pory roku oraz przyciemnienie obrazu w nocy.
- **ToggleModelTexture.cs** - przełącza model między widokiem z teksturą a jednolitym materiałem bez tekstur (podkład Google pozostaje bez zmian).
- **ScreenSpaceOutlineFeature.cs** - efekt renderowania URP rysujący krawędzie geometrii na podstawie głębi i normalnych w przestrzeni ekranu.

### Sceny i interfejs
- **SceneLoader.cs** - po uruchomieniu aplikacji wczytuje w tle, w trybie addytywnym, scenę eksploracji i ukrywa jej interfejs.
- **Play.cs** - przejście z menu do eksploracji i z powrotem: zmienia aktywną scenę, kamerę i widoczność elementów interfejsu.
- **AppManager.cs** - zamyka aplikację (w edytorze Unity kończy tryb Play).
- **AdminButtonClick.cs** - otwiera ukryty panel administratora po pięciokrotnym dotknięciu przycisku w odstępach nie dłuższych niż 4 s.
- **AdminPanelOnly.cs** - blokuje wskazane przyciski menu, dopóki panel administratora jest otwarty.
- **CloseSettings.cs** - zamyka panel ustawień.
- **ModalController.cs** - otwiera i zamyka okna interfejsu, tworząc pod nimi przezroczystą warstwę blokującą kliknięcia.
- **UiModalState.cs** - globalny licznik otwartych okien (klasa UIModalState); gdy dowolne okno jest otwarte, sterowanie kamerą jest wstrzymane.
- **UserSettingsPanel.cs** - panel ustawień użytkownika: prędkość kamery, próg przyspieszenia joysticka, czułość rozglądania i zmiany wysokości oraz język; ustawienia zapisywane są w PlayerPrefs.
- **SliderValueLabel.cs** - wyświetla bieżącą, minimalną i maksymalną wartość suwaka, a etykieta wartości przesuwa się razem z uchwytem.

### Zarządzanie tłumaczeniem
- **LocalizationManager.cs** - wczytuje tłumaczenia (polski i angielski) z pliku JSON w folderze `Resources` i powiadamia elementy interfejsu o zmianie języka.
- **LocalizedText.cs** - ustawia tekst etykiety na podstawie klucza tłumaczenia i odświeża go po zmianie języka.
- **LocalizedDropdown.cs** - tłumaczy opcje listy rozwijanej na podstawie kluczy tłumaczeń.
- **LocalizedDynamicText.cs** - obsługuje teksty zmieniane w trakcie działania aplikacji, np. instrukcje i wyniki pomiarów, z uwzględnieniem aktualnego języka.

### Diagnostyka i testy
- **FileLogger.cs** - zapisuje wszystkie komunikaty aplikacji wraz z czasem do pliku `GameLog.txt`.
- **FpsLogger.cs** - co 10 sekund zapisuje średnią liczbę klatek na sekundę i czas najdłuższej klatki; wykorzystany w testach wydajności opisanych w pracy.
