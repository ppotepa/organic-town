# Co jeszcze może mieć miasteczko — pełne rozumowanie w pięciu przebiegach

Data: 2026-12-17. To jest zbiór pomysłów z analizą, a nie plan. Wybrane rzeczy trafią do `ROADMAP.md` jako etapy
z przewidywaniami spisanymi przed testem, tak jak etapy 0–5.

## Jak rozumiem prośbę

Pytanie brzmi: czego miasteczku jeszcze brakuje? Podane pomysły to: większy teren na start, cmentarz i kościół,
kupowanie działek i budowanie domów, bank, podział na płcie K/M, kradzieże, pobicia, policja. Do tego „co jeszcze”.
Dla każdego pomysłu trzeba powiedzieć, jak zmienia NPC i jego mózg. „Głębia iteracji 5” rozumiem jako pięć
przebiegów myślenia, każdy głębszy od poprzedniego:

1. luźna lista bez oceniania;
2. łączenie w systemy i podpięcie pod to, co już działa;
3. co każdy system zmienia w NPC i w mózgu, z przykładem z miasteczka;
4. krytyka: ryzyka, kaskady, fundamenty, metoda;
5. synteza: etapy, hipotezy, kolejność, rekomendacja.

## Punkt wyjścia: co mówi kod

| Fakt | Co z niego wynika |
|---|---|
| Mapa ma 128 × 80 pól. Ścieżki trzymają osobne pole odległości dla każdego budynku | Mapa 2 × 2 większa to ok. 4 × więcej pamięci i czasu na ścieżki. Da się, ale trzeba to zmierzyć |
| Dwa sklepy z jedzeniem są wpisane na sztywno (24 miejsca w `Sim/`) | Każdy nowy sklep albo stragan wymaga najpierw uogólnienia na N sklepów |
| Ludzi jest zawsze 100. Kilka tablic ma rozmiar równy liczbie ludzi. Śmierć działa jako „nowy lokator w tym samym miejscu” | Narodziny i rodziny wymagają puli miejsc, np. 200, z których część jest „nienarodzona” |
| Decyzje mają 5 opcji. Mózg nie uczy się skutków, które przychodzą później (B5) | Kradzież, oszczędzanie i budowa domu to właśnie skutki odroczone. Bez naprawy uczenia mózg ich nie zrozumie |
| Krok kosztuje 0,079 ms. Przy 4000 min/s budżet to ok. 0,25 ms | Zapas jest ok. 3-krotny, nie więcej |
| Porażki przewidywań: puste agendy (D1), za rzadkie kłamstwa (S1), nauka nie pomaga (B5), kaskada wilki + strach (T6), efekty mniejsze niż szum (D4, S1) | Nowe systemy mogą dać tym hipotezom drugą szansę. Trzeba też liczyć moc testu przed rejestracją |

---

## Przebieg 1: burza mózgów (surowo, bez oceniania)

**Przestrzeń**
1. Większa mapa z dzielnicami: centrum, przedmieścia, wieś za rzeką.
2. Las i kamieniołom, czyli drewno i kamień do budowy.
3. Drogowskazy i mapa na rynku: wiedza o drodze zapisana w mieście, nie w głowie.
4. Noc i latarnie: w ciemności widać mniej.
5. Studnia i pragnienie.

**Życie i rodzina**
6. Płeć K/M i imiona według płci.
7. Zaloty, para, ślub.
8. Narodziny dzieci; dzieci rosną.
9. Pamięć dziecka rośnie z wiekiem; rodzice uczą dzieci, czyli przekazują gotowe ślady pamięci.
10. Szkoła i nauczyciel.
11. Dziedziczenie domu i pieniędzy.
12. Dziedziczenie wielkości mózgu z małą losową zmianą, czyli ewolucja.
13. Mózg kosztuje: większa pamięć to szybsze głodnienie.
14. Pogrzeb, cmentarz, groby.
15. Żałoba: długi smutek po bliskiej osobie, odwiedzanie grobu.
16. Legendy: historie opowiadane dalej po śmierci świadków.

**Własność i gospodarka**
17. Działki do kupienia i ceny ziemi.
18. Budowa domu: materiały, robotnicy, czas.
19. Bank: oszczędności z odsetkami.
20. Pożyczki, długi, niespłacenie.
21. Czynsz: właściciele i lokatorzy.
22. Więcej zawodów: drwal, murarz, strażnik, ksiądz, lekarz, nauczyciel, bankier, karczmarz.
23. Umiejętności rosnące z praktyką (pamięć „jak coś robić”).
24. Przedmioty: narzędzia, towary, rzeczy skradzione.
25. Handel między ludźmi (wymiana).
26. Podatki na wspólne rzeczy: most, policja.

**Przestępstwo i sprawiedliwość**
27. Kradzież ze spiżarni, ze sklepu, z kieszeni.
28. Pobicie: gniew, prowokacja, alkohol.
29. Zemsta, urazy, waśnie rodów.
30. Świadkowie: kogo widzieli, z rozmyciem z etapu 1.
31. Policja: patrole, aresztowania, areszt.
32. Sąd: zeznania ważone pewnością.
33. Niesłuszne skazania.
34. Łapówki (skorumpowany strażnik).
35. Samosąd, gdy policji brak.
36. Psy pilnujące domów.
37. Wina i wstyd (sumienie).

**Wiara i rytuały**
38. Kościół i niedzielna msza, gdzie wszyscy są naraz.
39. Śluby i pogrzeby jako wspólne wydarzenia.
40. Kalendarz: dni tygodnia, święta, dzień targowy.
41. Księga parafialna: kto się urodził, kto zmarł.

**Zdrowie i ciało**
42. Zaraźliwe choroby, przenoszone przez rozmowy.
43. Lekarz. Wiedza o lekach krąży jak plotka, także błędna („infodemia”).
44. Alkohol w karczmie: pijany gorzej zapamiętuje i łatwiej się bije.
45. Koszmary: sen odtwarza strach.

**Świat zewnętrzny**
46. Wędrowni kupcy i obcy, którzy przynoszą wieści.
47. Bandyci z zewnątrz.
48. Pożary, straż, ubezpieczenie w banku.
49. Powódź niszczy most; wspólna naprawa.

**Mózg (ulepszenia)**
50. Wyobrażanie sobie skutków przed decyzją (planowanie na modelu świata).
51. Model cudzego umysłu: „co X wie, czego X chce”.
52. Uogólnienia, np. „sklepy rano mają towar”.
53. Cierpliwość jako cecha: jak bardzo liczy się przyszłość.
54. Osobowość zmienia się z doświadczeniem.
55. Zaskoczenie przyspiesza naukę (jak dopamina).

---

## Przebieg 2: systemy i podpięcie pod to, co już jest

| System | Pomysły | Na czym buduje (już działa) | Czego brakuje w kodzie |
|---|---|---|---|
| A. Przestrzeń | 1–5, 49 | `Map`, `Paths`, pamięć tras, ścieżki wydeptane | N sklepów, dzielnice, szybkie ścieżki na dużej mapie |
| B. Życie i rodzina | 6–16 | cykl życia (5.5), domownicy (4.3), ślady osób, agenda | pula ludzi, narodziny, rozwój dzieci |
| C. Własność i gospodarka | 17–26 | pieniądze, spiżarnia, ceny (5.1), tablica jako zapis | rejestr własności i przedmiotów, cele wielodniowe |
| D. Przestępstwo i sprawiedliwość | 27–37 | zaufanie i kłamstwa (4.2), kłótnie (4.3), strach (2.1), jasność i rozmycie zapisu (1.1), polowania jako wspólne działanie | popęd gniewu, świadkowie, praca strażnika, areszt |
| E. Wiara, rytuały, instytucje | 38–41, 3 | tablica i przywódca (5.3), reguły ze snu (1.4) | dzień tygodnia w pamięci, kościół, wydarzenia |
| F. Zdrowie | 42–45 | choroba (2.3), plotki się zmieniają (4.1), odtwarzanie we śnie (1.4) | zarażanie, leczenie, stan upojenia |
| G. Świat zewnętrzny | 46–48 | zwierzęta jako zagrożenie, okrzyki, zaufanie | ludzie przychodzący i odchodzący z mapy |
| H. Mózg | 50–55, 9, 12, 13 | `Memory`, `Recall`, `BrainPolicy`, `Emotion` | uczenie skutków odroczonych, model innych, uogólnienia |

Z grupowania wychodzą dwa wspólne motywy.

**Motyw 1: instytucje jako pamięć zewnętrzna.** Tablica (już jest), księga w banku, akta policji, księga
parafialna, nagrobki, drogowskazy: wszystkie zapisują coś, co nie blaknie i nie zmienia się przy przekazywaniu.
Pamięć w głowie robi jedno i drugie. Pytanie badawcze: czy miasto z instytucjami zmniejsza przewagę dużych mózgów
nad małymi? Tablica w T3 dała tylko +3,2 pp wiedzy, ale była jedna i mała.

**Motyw 2: czas odroczony.** Oszczędzanie, budowa, kara za kradzież, dług, wychowanie dziecka: nagrody i kary
przychodzą po dniach. Obecny mózg tego się nie uczy (B5). Naprawa uczenia (system H) jest więc fundamentem dla
C i D, a nie dodatkiem.

---

## Przebieg 3: co każdy system zmienia w NPC i w mózgu

### A. Przestrzeń
- **Przykład:** Ada mieszka na przedmieściu za rzeką, do piekarni ma 120 pól. Mały mózg nie pamięta drogi przez
  nowe osiedle i błądzi. Duży wybiera dalszy, ale pewniejszy sklep.
- **NPC:** „moja okolica” (dzielnica domu).
- **Pamięć:** trasy i „gdzie co jest” stają się ważniejsze, bo budynków jest 3 razy więcej. Drogowskaz to ślad,
  który można przeczytać zamiast zapamiętać.
- **Decyzje:** bliski, gorszy sklep czy daleki, lepszy.
- **Pytanie o mózg:** czy różnica między małymi a dużymi mózgami rośnie z wielkością świata? B2 dał tylko 1,84 ×
  na małej mapie.

### B. Życie i rodzina
- **Przykład:** Ola i Bo lubią się od pięciu dni, biorą ślub w kościele, rodzi się Kai. Kai zaczyna z 8 miejscami
  pamięci i rośnie. Mama mówi mu „w piekarni rano jest chleb”, więc dostaje gotowy ślad o źródle „mama”, któremu
  ufa najbardziej.
- **NPC:** płeć, wiek, partner, rodzice, dzieci. Dziecko ma małą pamięć i mały budżet uwagi, które rosną z wiekiem.
- **Pamięć:**
  - ślady „od rodzica” z wysokim zaufaniem;
  - wspomnienia zmarłych zostają;
  - grób to miejsce z silnym uczuciem.
- **Popędy:**
  - przywiązanie: tęsknota za partnerem i dziećmi;
  - żałoba: smutek, który znika powoli, przez dni.
- **Decyzje:** zalecać się, odwiedzić grób, nakarmić dziecko z własnej spiżarni.
- **Eksperyment flagowy:** dziedziczenie wielkości pamięci plus koszt energii mózgu daje ewolucję. Pytanie:
  - czy w trudniejszym świecie (więcej sklepów, zima, przestępstwa) wygrywają większe mózgi?
  - czy w łatwym świecie wygrywają mniejsze, bo zjadają mniej?

  To najmocniejsze pytanie o mózgi w całym projekcie.
- **Płeć:** tylko do par i narodzin. Żadnych wpisanych różnic w zachowaniu (patrz przebieg 4).

### C. Własność i gospodarka
- **Przykład:** Rex zbiera 300 monet przez 8 dni i kupuje działkę na przedmieściu. Wynajmuje dwóch murarzy i drwala,
  a po 3 dniach ma dom i wyprowadza się od brata. Jego sąsiad Jur zazdrości.
- **NPC:** oszczędności, długi, majątek (działki, domy), umiejętności.
- **Pamięć:**
  - nowe rodzaje śladów: „obietnica / dług” (komu, ile, do kiedy) oraz „umiejętność”. Umiejętność to pamięć
    „jak coś robić”: nie blaknie jak epizody, rośnie z praktyką;
  - zapis w banku to pamięć zewnętrzna.
- **Popędy:** ambicja i status (porównanie z sąsiadami, czyli zazdrość), poczucie bezpieczeństwa finansowego.
- **Decyzje:** oszczędzać, pożyczyć, spłacić, kupić działkę, budować, pracować na budowie, wynająć.
- **Agenda wreszcie pełna:** projekty wielodniowe („uzbierać 300”, „zbudować dom”). D1 dostaje drugą szansę.
- **Sygnał uczenia:** odroczony o dni, więc wymaga naprawy uczenia (H).
- **Pytanie o mózg:** czy cierpliwość (cecha) przewiduje bogactwo? Czy nierówność rośnie z czasem?

### D. Przestępstwo i sprawiedliwość
- **Przykład:**
  1. Jur jest głodny, nie ma pieniędzy, jest niecierpliwy i mało ugodowy. Widzi, że Pia wyszła z domu, i kradnie
     dwa bochenki.
  2. Sąsiad Tam widział „kogoś” o 21:00, ale akurat rozmawiał. Jego wspomnienie ma jasność 0,2 i myli Jura
     z podobnym Rexem. Tam zeznaje „chyba Rex”, więc strażnik aresztuje Rexa.
  3. Rex ma odtąd uraz do Tama, a brat Rexa bije Tama w karczmie. Zaczyna się waśń dwóch domów.
- **NPC:** gniew (popęd), urazy do konkretnych osób, wyrok i areszt, rzeczy skradzione.
- **Pamięć:**
  - nowy rodzaj śladu, „zdarzenie”: co, gdzie, kiedy, kto, z pewnością;
  - świadkowie korzystają z jasności i pomyłek z etapu 1. Pomyłka sklepów (piekarnia ↔ targ) zamienia się
    w pomyłkę osób podobnych z wyglądu;
  - plotka „X kradnie” krąży i się zmienia.
- **Popędy:**
  - gniew: rośnie po krzywdzie, prowokacji, alkoholu, opada z czasem;
  - strach przed karą: z pamięci, ile razy widziałem albo słyszałem o aresztowaniu;
  - wina i wstyd: kara wewnętrzna, silna u sumiennych.
- **Decyzje:** ukraść albo nie, uderzyć albo odejść, zgłosić albo milczeć, zemścić się, pilnować domu, zeznać;
  strażnik dodatkowo patroluje.
- **Sygnał uczenia:** zysk jest teraz, kara może przyjść później. To idealny test mózgu: niecierpliwi kradną,
  kiedy z pamięci wychodzi im, że ryzyko jest małe.
- **Policja:** patroluje tam, gdzie pamięć zgłoszeń mówi „tam kradną” (jak mapa zagrożeń, tylko od ludzi).
  Odstraszanie działa przez przekonania: pamięć widzianych patroli i aresztowań, a nie samą obecność.
- **Sąd:** sędzia waży zeznania ich pewnością. Niesłuszne skazania wynikają z pamięci świadków, więc da się je
  policzyć.
- **Druga szansa dla S1:** złodzieje często kłamią („to nie ja”), więc zaufanie ma wreszcie sygnał do wykrycia.

### E. Wiara, rytuały, instytucje
- **Przykład:** w niedzielę o 10:00 cała wieś jest w kościele. Przez godzinę wymienia się tam więcej plotek niż
  przez dzień w karczmie. Ksiądz ogłasza, kto umarł i kto bierze ślub. Księga parafialna pamięta wszystkich, nawet
  gdy ludzie zapomną.
- **NPC:** przynależność do wspólnoty (cecha i popęd), przestrzeganie norm.
- **Pamięć:**
  - kalendarz: dzień tygodnia staje się częścią kontekstu, więc reguły ze snu mogą brzmieć „w środę jest targ”;
  - normy jako wyuczone oczekiwania, np. wspólnota karze kradzież wstydem.
- **Decyzje:** iść na mszę, na ślub, na pogrzeb, na targ.
- **Pytanie o mózg (H1 niżej):** czy instytucje zmniejszają przewagę dużych mózgów?

### F. Zdrowie
- **Przykład:** grypa przechodzi przez rozmowy w karczmie. Plotka „czosnek leczy” zmienia się po drodze w „cebula
  leczy”, więc ludzie jedzą cebulę zamiast iść do lekarza.
- **NPC:** zakażenie (najpierw ukryte, potem objawy), upojenie (alkohol we krwi), niedospanie.
- **Pamięć:**
  - wiedza o leczeniu, prawdziwa i fałszywa;
  - pijany ma niski budżet uwagi, więc zapisuje rozmyte wspomnienia. Ten mechanizm już istnieje (1.1).
- **Koszmary:** sen odtwarza silne ślady strachu, więc rano strach jest wyższy. To połączenie snu (1.4)
  i strachu (2.1).
- **Pytanie o mózg:**
  - czy towarzyskość zwiększa zarażenia?
  - czy duży mózg chroni, bo pamięta, kto był chory?
  - czy fałszywe leki krążą dłużej wśród małych mózgów?

### G. Świat zewnętrzny
- **Przykład:** w środę przyjeżdża kupiec z wieściami z innego miasta. Raz na sezon napadają bandyci i wieś musi
  się zorganizować (wspólna obrona jak polowanie).
- **NPC:** obcy, czyli nieznana osoba: zaufanie do obcych, ciekawość albo ostrożność.
- **Pamięć:** osoby spoza miasta, wieści, których nie da się sprawdzić.
- **Pytanie o mózg:** jak szybko miasto uczy się, czy obcy mówią prawdę?

### H. Mózg (fundament)
- **H-a. Wyobraźnia (planowanie na modelu):** przed wyborem NPC przypomina sobie, co było po podobnych wyborach
  (np. po kradzieży areszt dwa dni później), i liczy z tego wartość. Rozwiązuje problem B5.
- **H-b. Ślady uprawnień:** nagroda trafia też do wcześniejszych decyzji. „Kupiłem, a potem zjadłem w domu”
  przypisuje zysk zakupowi, a nie powrotowi do domu.
- **H-c. Cierpliwość jako cecha:** jak mocno liczy się przyszłość. Impulsywność wynika z osobowości.
- **H-d. Model cudzego umysłu:** „co X wie” (komu co mówiłem) i „czego X chce”. Potrzebny do kłamstw celowanych,
  sądów i handlu.
- **H-e. Uogólnienia (pamięć znaczeń):** „sklepy rano mają towar”, „wilki są groźne”, „ci z domu 12 kradną”.
  Uprzedzenie jako uogólnienie z kilku przykładów da się zmierzyć.
- **H-f. Pamięć umiejętności:** „jak coś robić”.
- **H-g. Rozwój:** pojemność pamięci rośnie od dzieciństwa.
- **H-h. Koszt mózgu:** energia.
- **H-i. Zmienna osobowość:** ofiara pobicia staje się bardziej lękliwa.
- **Wniosek:** większość nowych systemów ma skutki odroczone, więc H-a i H-b trzeba zrobić najpierw.

---

## Przebieg 4: krytyka

1. **Kaskady (lekcja z T6).** Przestępstwa, strach i policja mogą zamknąć wszystkich w domach: strach przed
   złodziejem działa jak strach przed wilkiem. Co z tym robić:
   - każdy system ma przełącznik;
   - zanim coś trafi do ustawień domyślnych, przechodzi test w parach (każdy przełącznik z każdym, na kilku
     ziarnach);
   - głód miasta jest „bezpiecznikiem” w każdym teście.
2. **Fundamenty, bez których nic nie ruszy:**
   - N sklepów zamiast 2;
   - pula ludzi, żeby były narodziny;
   - rejestr własności i przedmiotów: kto ma działkę, dom, bochenek, monetę, rzecz skradzioną;
   - uczenie skutków odroczonych;
   - pomiar wydajności ścieżek na dużej mapie.
3. **Moc testu.** D4 i S1 przepadły, bo efekt był mniejszy niż szum. Reguła na przyszłość:
   - przed rejestracją zmierzyć rozrzut między ziarnami (na ziarnach roboczych);
   - rejestrować tylko efekty co najmniej 3 razy większe od tego rozrzutu;
   - używać 10 ziaren zamiast 5. Czas na to pozwala.
4. **Dekoracja czy nauka.** Każdy system musi zadawać pytanie o mózg. Same latarnie to dekoracja. „Ciemność obniża
   jasność zapisu u świadków” to już pytanie.
5. **Płeć bez stereotypów.** Nie wpisujemy różnic w zachowaniu (agresja, zawody, opieka nad dziećmi). Wyniki
   mówiłyby wtedy o naszych założeniach, a nie o mózgach.
   - Płeć służy tylko do par i narodzin.
   - Wszystkie zawody są dostępne dla wszystkich.
   - Pary mogą być dowolne; dzieci rodzą się parom K + M, a inne pary mogą adoptować sieroty.
6. **Przemoc abstrakcyjnie:** liczby obrażeń i wpis w logu, bez szczegółów.
7. **Trauma a małe mózgi (P4, M3).** Silne emocje wzmacniają zapis, a to szkodziło małym pamięciom. Krzywdy dają
   silne emocje, więc małe mózgi mogą zostać zalane wspomnieniami krzywd. To da się przewidzieć i warto zbadać
   (trauma zajmuje miejsca w pamięci).
8. **Wydajność.** Kradzież, świadkowie i policja to ciągłe „kto jest obok”. Potrzebna jest siatka przestrzenna
   (pola mapy pogrupowane w kratki) zamiast przeszukiwania wszystkich ludzi co minutę.
9. **Kto pisze kod.**
   - Tańsze agenty (Sonnet, niski wysiłek) dobrze robią rzeczy dokładnie opisane.
   - Mechanizmy wymagające projektu (wyobraźnia, sąd) lepiej robi lead albo agent z wyższym wysiłkiem.
10. **Zrozumiałość.** Zakładka „Why” pokazuje składniki decyzji. Do przestępstw potrzebna jest „kartoteka”
    i odpowiedź na „dlaczego ukradł”.

**Które porażki dostają drugą szansę:**

| Porażka | Dlaczego padła | Co ją sprawdzi ponownie |
|---|---|---|
| D1 (agendy) | agendy prawie puste | projekty: oszczędzanie, budowa domu |
| S1 (kłamcy) | kłamstwa w 4,5 % wypowiedzi | złodzieje zaprzeczający, fałszywe oskarżenia wrogów |
| B5 (nauka) | nagroda przychodzi później i trafia do złej decyzji | ślady uprawnień, wyobraźnia, kradzież z karą odroczoną |
| M3 / P4 (emocje szkodzą małym) | silne ślady wypierają ważne | trauma po pobiciu i kradzieży |
| T4a (zwierzęta) | wilki bez kontroli zjadają sarny | psy, myśliwi jako zawód, wilki unikające ludzi |

---

## Przebieg 5: synteza — propozycja etapów 6–11

### Etap 6: fundamenty i mózg, który się uczy (najpierw)

| # | Co |
|---|---|
| 6.1 | N sklepów zamiast 2 (uogólnienie, bez zmiany zachowania przy 2) |
| 6.2 | Pula ludzi: stałe miejsca, część nieaktywna; narodziny i przyjazdy aktywują miejsce |
| 6.3 | Rejestr własności i przedmiotów (kto ma co) |
| 6.4 | Siatka przestrzenna: szybkie „kto jest obok” |
| 6.5 | Uczenie odroczone: ślady uprawnień + cierpliwość jako cecha |
| 6.6 | Wyobraźnia: przed wyborem przypomnij sobie skutki podobnych wyborów |
| 6.7 | Większa mapa z dzielnicami (przełącznik rozmiaru) i pomiar wydajności |

Przewidywania do spisania: nauka obniża głód (B5 ponownie); różnica małe/duże mózgi rośnie z wielkością mapy;
okno trzyma ≥ 58 fps.

### Etap 7: rodzina i pokolenia
- Płeć, zaloty, śluby, narodziny.
- Dzieci: pamięć rośnie, rodzice uczą.
- Dziedziczenie majątku, pogrzeby, cmentarz, żałoba, legendy.
- **Flagowo:** dziedziczenie wielkości mózgu i koszt energii, czyli ewolucja.

Przewidywania do spisania:
- dzieci uczone przez rodziców szybciej poznają sklepy;
- historia przeżywa ostatniego świadka;
- po wielu pokoleniach średni mózg rośnie w trudnym świecie i maleje w łatwym. To wymaga długich biegów.

### Etap 8: własność i gospodarka
- Działki; budowa (drewno, kamień, robotnicy).
- Bank: oszczędności, odsetki, pożyczki, niespłacenie.
- Czynsz; zawody i umiejętności; podatki.

Przewidywania do spisania: cierpliwi się bogacą; nierówność rośnie; agendy są pełne (D1 ponownie).

### Etap 9: przestępstwo i sprawiedliwość
- Kradzież; gniew i pobicia; zemsta i waśnie.
- Świadkowie z jasnością i pomyłkami.
- Policja z patrolami według pamięci zgłoszeń; sąd z zeznaniami ważonymi pewnością; areszt.
- Odstraszanie przez przekonania; wina i wstyd; łapówki; samosąd; psy.

Przewidywania do spisania:
- kradzieże rosną z nierównością i niecierpliwością;
- policja działa głównie przez przekonania. Test: policja niewidoczna (nikt nie widzi aresztowań) kontra widoczna;
- świadkowie zajęci podczas zdarzenia częściej wskazują niewinnych;
- zaufanie wykrywa złodziei (S1 ponownie).

### Etap 10: wiara, rytuały, instytucje
- Kościół i msza; kalendarz w pamięci; śluby i pogrzeby jako wydarzenia.
- Księga parafialna, drogowskazy, dzień targowy z wędrownym kupcem.

Przewidywanie główne: instytucje zmniejszają różnicę między małymi a dużymi mózgami o co najmniej 30 %.

### Etap 11: zdrowie i świat zewnętrzny
- Zaraza przez kontakt, lekarz, fałszywe leki.
- Alkohol, koszmary.
- Obcy i bandyci, pożary, powódź i wspólna naprawa mostu.

### Wielkie hipotezy całości

| # | Hipoteza | Etap |
|---|---|---|
| H1 | Instytucje (pamięć zewnętrzna) wyrównują szanse małych mózgów | 10 (i 5.3) |
| H2 | Przestępczość wynika z niecierpliwości × przekonania o ryzyku × potrzeby; policja działa przez pamięć, nie przez samą obecność | 9 |
| H3 | Niesłuszne skazania wynikają przewidywalnie z uwagi świadków w chwili zdarzenia | 9 (na 1.1) |
| H4 | Złożoność świata wybiera wielkość mózgu (ewolucja z kosztem energii) | 7 |
| H5 | Legendy przeżywają świadków i zmieniają się z pokoleniami | 7 (na 4.1) |
| H6 | Nierówność majątku zwiększa kradzieże; bank może to złagodzić albo pogłębić | 8–9 |

### Kolejność i zależności

```
6 (fundamenty, uczenie) ─┬─> 7 (rodzina, ewolucja) ──────────┐
                         └─> 8 (własność) ─> 9 (przestępstwo) ┴─> 10 (instytucje) ─> 11 (zdrowie, świat)
```

Etap 9 wymaga etapu 8 (musi być co ukraść) i 6.5–6.6 (żeby kara czegoś uczyła).

### Szybkie wygrane (małe, efektowne, na tym, co już jest)
- Cmentarz i pogrzeby na istniejącym cyklu życia.
- Alkohol: niższy budżet uwagi (mechanizm 1.1 jest gotowy).
- Koszmary (sen 1.4 + strach 2.1).
- Kalendarz z dniem targowym.
- Drogowskazy.

### Rekomendacja
1. Zacząć od etapu 6. Bez uczenia skutków odroczonych każdy nowy system znowu skończy jako „reguły w przebraniu”,
   jak mózg w etapie 3.
2. Pierwszym dużym systemem zrobić przestępstwo (etap 9, po minimalnej własności z etapu 8). Najlepiej sprawdza
   mózg: pamięć świadków, zaufanie, uczenie z kary, cierpliwość.
3. Alternatywa: ewolucja mózgów (etap 7). Naukowo najciekawsza, ale wymaga długich biegów i puli ludzi.
