# Beredskapsportalen – ressurs- og behovsportal for Totalforsvaret

Vi i gruppen holder på å lage applikasjonen slik at den har offentlige aktører som melder behov, ressursleverandør som registrerer ressurser, slik at dispatch team kan koble dem sammen. Kriseledelsen funker som administrator og kan tildele roller til brukere, registrere hendelser, i tillegg til å ha større oversikt over de ulike delene av applikasjonen. Dette er en prototype fortsatt.

## Innhold

1. [Drift](#drift)
2. [Arkitektur](#arkitektur)
3. [Databasen (ER-modellen)](#databasen-er-modellen)
4. [Roller og arbeidsflyt](#roller-og-arbeidsflyt)
5. [Sikkerhet](#sikkerhet)
6. [Testing – scenarier og resultater](#testing--scenarier-og-resultater)
7. [Dokumentasjon i koden](#dokumentasjon-i-koden)
8. [Bruk av KI](#bruk-av-ki)

## Drift

### Det du trenger

- [Docker Desktop](https://www.docker.com/products/docker-desktop/) (må kjøre, krever virtualisering/WSL 2 på Windows)
- [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0) for å bygge, teste og lage migrasjoner lokalt

### Start app og database i Docker

```sh
cp .env.example .env          # Windows PowerShell: Copy-Item .env.example .env
# Bytt ut de to passordene i .env med lange, tilfeldige verdier
docker compose up --build
```

Åpne <http://localhost:8080>. `docker-compose.yml` starter to containere:

| Tjeneste | Innhold |
| --- | --- |
| `mariadb` | MariaDB 10.11.19. Databasen lagres i volumet `mariadb-data`. Porten er ikke åpen utenfor Docker. |
| `heimevernet` | Nettsiden. Den venter til databasen er klar, kjører EF Core-migrasjonene (lager tabellene fra ER-modellen) og legger inn roller og demodata. |

Nyttige kommandoer:

```sh
docker compose logs -f heimevernet      # se loggen til appen
docker compose stop                     # stopp (data beholdes)
docker compose down -v                  # stopp og SLETT databasen
```

> **Første gang etter ER-ombyggingen:** Databasen har fått nye tabeller (Bruker, Ressurs, Behov osv.) og kan ikke oppgraderes fra den gamle strukturen. Har du kjørt en eldre versjon før, må den gamle databasen slettes én gang med `docker compose down -v` før `docker compose up --build`. Det samme gjelder databasen på Render/Aiven.

### Demokontoer

`SEED_DEMO_ACCOUNTS=true` (standard i `docker-compose.yml`) lager én konto per rolle, noen ekstra leverandør- og aktørkontoer og demodata å teste med: 14 hendelser, rundt 120 behov, 30 ressurser og om lag 100 forespørsler og tildelinger. Passordet er `Dragoncool22!` med mindre `DEMO_ACCOUNT_PASSWORD` er satt.

| E-post | Rolle |
| --- | --- |
| `offentlig@gmail.com` | Offentlig aktør |
| `ressurs@gmail.com` | Ressursleverandør |
| `dispatch@gmail.com` | Dispatch-team |
| `kriseledelse@gmail.com` | Kriseledelse |

Kontoene har kjent passord og skal bare brukes til demo. Slå av `SEED_DEMO_ACCOUNTS` og slett kontoene etterpå.

### Første kriseledelse-konto uten demodata

Sett `ADMIN_EMAIL` og `ADMIN_PASSWORD` i `.env` før oppstart. Da lages en konto med rollen Kriseledelse, som kan gi andre brukere roller under «Brukere». Fjern verdiene fra `.env` etterpå. Har du ikke tilgang til en kriseledelse-konto, kan en eksisterende konto oppgraderes fra terminalen:

```sh
docker compose exec heimevernet dotnet HeimevernetInnlevering1.dll --promote-admin din@epost.no
```

### Kjøre appen uten Docker

Appen trenger en MariaDB og leser tilkoblingen fra `ConnectionStrings__DefaultConnection` eller fra `MARIADB_HOST`, `MARIADB_PORT`, `MARIADB_DATABASE`, `MARIADB_USER` og `MARIADB_APP_PASSWORD`. Sett disse og kjør `dotnet run`.

### Endre databasen (migrasjoner)

Endrer dere en entitetsklasse i `Models/Entities` eller oppsettet i `Data/AppDbContext.cs`, lag en ny migrasjon og commit den:

```sh
dotnet tool install --global dotnet-ef --version 9.0.22
dotnet ef migrations add BeskrivendeNavn
```

Migrasjonen kjøres automatisk når appen starter. EF Core 9.0.22 og Pomelo 9.0.0 brukes fordi Pomelo ikke støtter EF Core 10 ennå.

## Arkitektur

```text
Nettleser ──► Controllers ──► WorkflowService / DashboardService ──► AppDbContext (EF Core) ──► MariaDB
                 │                         (forretningsregler)            (ER-modellen)
                 └──► Views (Razor) + wwwroot (CSS, JS, Leaflet-kart, ikoner)
```

| Mappe | Innhold |
| --- | --- |
| `Models/Entities` | De 14 tabellene som C#-klasser |
| `Models/Enums.cs` | Gyldige statusverdier som enums. `DbValueConverter` lagrer dem som de samme tekstene i databasen. |
| `Data/AppDbContext.cs` | Oversetter klassene til tabeller: navn, kolonner, lengder, nøkler, fremmednøkler og kardinaliteter |
| `Data/SeedData.cs` | Behovstyper, ressurstyper og koblingen mellom dem (legges inn av migrasjonen) |
| `Migrations` | EF Core-migrasjonene. `ErModell` lager tabellene fra ER-diagrammet, de senere legger til nye kolonner og tabeller, `DatabaseIntegritet` legger inn CHECK-constraints og fremmednøklene på loggen, og `ReservedWithinStock` hindrer at mer reserveres enn det som finnes. |
| `Services/WorkflowService.cs` | All forretningslogikk: registrering, verifisering, forespørsel, tildeling og fremdrift. Sjekker rolle og eierskap og logger hver handling. |
| `Services/DashboardService.cs` | Henter det hver rolle skal se på «Oversikt» |
| `Controllers` | `Home` (forside, kart, ressurser), `Behov` (meld behov), `Hendelse`, `Operations` (forespørsler/tildelinger), `Messages` (meldinger), `Search` (søk), `Tema` (lys/mørk modus), `Account`, `Admin` |
| `Views` | Razor-sider. Kart med Leaflet ligger i `Views/Home/Map.cshtml` og `Views/Behov/Registrer.cshtml`. |
| `wwwroot/lib/leaflet` | Kartbiblioteket Leaflet 1.9.4, lagret lokalt (ingen ekstern CDN) |
| `tests` | Integrasjonstester mot MariaDB (`MariaDbIntegrationTests`) og frontend-tester (`Frontend`) |

**Kart:** Nesten alt lages på serveren i C#: hvor kartet starter, hvilke ressurser som vises (filteret), symbolene og popup-teksten (`KartVisning` og `RessursIkon`). Det eneste JavaScript-et er `wwwroot/js/kart.js`, som tegner dette med Leaflet og fyller ut breddegrad/lengdegrad når man klikker i kartet i et skjema. Kartflisene hentes fra OpenStreetMap. Stedsnavn for et punkt finner serveren hos OpenStreetMap Nominatim når skjemaet lagres, med koordinater som reserve. «Finn sted» søker på serveren i `wwwroot/data/norway-localities.json` (GeoNames, CC BY 4.0), og spør bare Nominatim hvis stedet ikke finnes der (`Services/Stedssok.cs`).

**Uten JavaScript:** Menyen på mobil åpnes med en avkrysningsboks og CSS, feltet for «Annen type …» vises med CSS (`:has`), lys/mørk modus lagres i en informasjonskapsel som C# leser (`TemaController`), og etter en statusendring sender serveren deg tilbake til samme sted på siden med et `#anker` i adressen.

## Databasen (ER-modellen)

Tabellene bygger på ER-diagrammet fra Mappeinnlevering 1, utvidet til 14 tabeller (se avvikene under):

| Tabell | Primærnøkkel | Fremmednøkler |
| --- | --- | --- |
| Bruker | BrukerID | – |
| Rolle | RolleID | – |
| BrukerRolle | (BrukerID, RolleID) | Bruker, Rolle |
| Hendelse | HendelseID | OpprettetAv → Bruker |
| Behovstype | BehovstypeID | – |
| Ressurstype | RessurstypeID | – |
| BehovstypeRessurstype | (BehovstypeID, RessurstypeID) | Behovstype, Ressurstype |
| Behov | BehovID | BehovstypeID, RegistrertAv → Bruker, HendelseID (kan være tom) |
| Ressurs | RessursID | RessurstypeID, EierID → Bruker |
| Verifisering | VerifiseringID | RessursID, VerifisertAv → Bruker |
| Forespørsel | ForespørselID | BehovID, RessursID, SendtAv → Bruker |
| Tildeling | TildelingID | ForespørselID (unik: én tildeling per forespørsel) |
| Hendelseslogg | LoggID | UtførtAv → Bruker, HendelseID, BehovID og ForespørselID (kan være tomme). RessursID har bevisst ingen fremmednøkkel. |
| Melding | MeldingID | SendtAv → Bruker, Mottaker → Bruker |

Kardinalitetene fra rapporten håndheves av fremmednøklene, for eksempel Forespørsel 1 – 0..1 Tildeling med en unik indeks. Brukere med data kan ikke slettes ved et uhell (`ON DELETE RESTRICT`). Koblingstabellene og Verifisering bruker `CASCADE`, og koblingene fra Behov og Hendelseslogg bruker `SET NULL`.

Statusfeltene er `VARCHAR` med verdiene fra rapporten. Både koden (`Models/Enums.cs`) og CHECK-constraints i databasen sørger for at bare disse brukes:

| Felt | Verdier |
| --- | --- |
| Ressurs.Status | venter på verifisering, tilgjengelig, forespurt, tildelt, i bruk, returnert, utilgjengelig, avvist |
| Behov.Status / Prioritet | ny, vurderes, tildelt, løst / akutt, planlagt |
| Forespørsel.Svar | venter, godtatt, avslått (+ avbrutt) |
| Tildeling.Fremdrift | bekreftet, på vei, fremme, fullført |
| Verifisering.Resultat | godkjent, avvist |
| Hendelse.Status / Prioritet | planlagt, aktiv, avsluttet / lav, medium, høy |

**Avvik fra ER-diagrammet, og hvorfor:**

- **ASP.NET Core Identity** bruker Bruker, Rolle og BrukerRolle til innlogging og legger til noen tekniske kolonner (`UserName`, `SecurityStamp`, `LockoutEnd` osv.) som trengs for sikker innlogging og utestenging. TofaktorNøkkel er ikke med i Bruker: tofaktorinnlogging er ikke laget ennå, og når den blir det, lagrer Identity nøkkelen i hjelpetabellen `BrukerToken`. Identity har også hjelpetabellene `BrukerClaim`, `BrukerInnlogging` og `RolleClaim`.
- **Stedsnavn** på Ressurs og Behov er lagt til, slik at sider og kart kan vise «Hamar» i stedet for bare koordinater.
- **Hendelseslogg** er en ekstra tabell som logger hvem som gjorde hva, når og hvorfor. Den brukes til historikken på hver ressurs og forespørsel.
- **Melding** er en ekstra tabell for meldinger mellom brukere. En gruppemelding lagres som én rad per mottaker.
- **Nye kolonner:** Ressurs har fått Antall, Enhet, ErForbruksvare og ReservertAntall, Forespørsel har fått Antall, Tildeling har fått felt for leveransen (levert antall, forventet ankomst, mottakskontakt, bekreftet overlevering og avvik), og Hendelse har fått prioritet og posisjon.
- **Fire roller:** Verifiseringsansvarlig er fjernet, og dispatch verifiserer ressursene. Det krevde bare at én rad i Rolle ble fjernet.
- **Forespørsel.Svar = «avbrutt»** brukes når dispatch trekker en forespørsel tilbake før tildeling.
- **Samtidighetskontroll:** Ressurs.Status, Behov.Status, Forespørsel.Svar og Tildeling.Fremdrift brukes som samtidighetsfelt i EF Core. Prøver to dispatchere å forespørre eller tildele samme ressurs samtidig, lykkes bare den ene, uten ekstra kolonner.
- **Ressurs.Status lagres** (bevisst unntak fra 3NF, som beskrevet i rapporten), slik at kart og lister kan filtrere raskt.

## Roller og arbeidsflyt

| Rolle | Kan |
| --- | --- |
| Offentlig aktør | Melde behov med type, antall, frist, kontaktperson og punkt i kartet, og knytte behovet til en hendelse. Se egne behov. |
| Ressursleverandør | Registrere, redigere og slette egne ressurser med punkt i kartet, sette tilgjengelig/utilgjengelig og svare på forespørsler |
| Dispatch-team | Godkjenne eller avvise ressurser (avvisning krever begrunnelse, ikke egne ressurser). Se åpne behov med passende verifiserte ressurser (filtrert via BehovstypeRessurstype), sende forespørsler, tildele og oppdatere fremdrift |
| Kriseledelse | Opprette og avslutte hendelser, prioritere og lukke behov, følge tildelinger og hendelsesloggen, gi brukere roller, endre kontaktinformasjonen deres og slette eller deaktivere brukere (brukere med data deaktiveres i stedet for å slettes) |

Flyten fra rapporten:

1. En ressurs registreres og får status **venter på verifisering**.
2. Dispatch godkjenner den, og ressursen blir **tilgjengelig**. Godkjenningen gjelder i 30 dager.
3. En offentlig aktør melder et behov (**ny**).
4. Dispatch sender en forespørsel. Ressursen blir **forespurt** og behovet **vurderes**.
5. Eieren **godtar** eller **avslår**. Ved avslag blir ressursen tilgjengelig igjen.
6. Dispatch tildeler (bare etter at eieren har godtatt). Ressursen og behovet blir **tildelt**.
7. Fremdrift: **bekreftet → på vei → fremme** (ressursen er **i bruk**) **→ fullført** (ressursen er **returnert**).
8. En returnert ressurs må verifiseres på nytt før den kan brukes igjen. Kriseledelsen setter behovet til **løst**.

## Sikkerhet

- **Passord** lagres bare som hash av ASP.NET Core Identity. De må ha minst 12 tegn med store og små bokstaver og minst ett tall. Spesialtegn kreves ikke, fordi lengde gir mer sikkerhet enn rare tegn og gjør passordet lettere å huske.
- **Utestenging:** Kontoen låses i 15 minutter etter 5 feil passord.
- **Rollebasert tilgang:** Alle kontrollere har `[Authorize]`, og hver handling sjekker rolle og eierskap en gang til i `WorkflowService`. Det holder altså ikke å skjule knapper.
- **Registrering:** Man kan bare velge Ressursleverandør eller Offentlig aktør selv. Dispatch og Kriseledelse tildeles av kriseledelsen. En dispatch-bruker kan ikke godkjenne sin egen ressurs.
- **Rolleendring:** Brukeren logges ut ved neste forespørsel (security stamp sjekkes ved hver forespørsel).
- **CSRF-beskyttelse:** Alle POST-skjemaer har antiforgery-token.
- **SQL-injeksjon:** EF Core bruker parametriserte spørringer.
- **Informasjonskapsler** er `HttpOnly` og `SameSite=Lax`. Data Protection-nøklene lagres i volumet `identity-keys`.
- **Hemmeligheter:** Passord ligger i `.env`, som ikke er i Git. Databasen er ikke tilgjengelig utenfor Docker-nettverket, og appen bruker en egen databasebruker, ikke root.
- **Stedsnavn** settes av serveren, slik at det nettleseren sender ikke stoles på. Stedsnavn og tekst HTML-escapes i visning.
- **Samtidighet:** `CreateRequestAsync` låser behovsraden (`SELECT ... FOR UPDATE`) slik at to dispatchere ikke kan reservere mer enn det som mangler. Sjekk-constrainten `CK_Ressurs_Reservert` sørger for at `ReservertAntall <= Antall`.
- **Tidssone:** Frister og starttidspunkt som brukeren skriver inn tolkes som norsk tid (Europe/Oslo) og lagres som UTC.
- **Tofaktor:** Appen aktiverer ikke tofaktor; innlogging med en konto som krever det avvises med en melding.
- **Kjent svakhet:** NuGet varsler om en moderat sårbarhet i `MySqlConnector 2.4.0` (GHSA-473q-m89c-ghf8), som følger med Pomelo 9.0.0. Den bør oppdateres når Pomelo gir ut en ny versjon.

## Testing – scenarier og resultater

### Automatiske tester

```sh
# Frontend-tester (Node.js, ingen pakker kreves)
node --test tests/Frontend/*.test.cjs

# Integrasjonstester mot ekte MariaDB: sett MARIADB_HOST/PORT/DATABASE/USER/APP_PASSWORD først.
# Hver test lager og sletter sin egen database, så brukeren må ha rett til CREATE/DROP DATABASE.
dotnet test tests/MariaDbIntegrationTests/MariaDbIntegrationTests.csproj

# Eller i Docker, mot en isolert database:
docker compose -p heimevernet-test --profile integration run --build --rm mariadb-integration-tests
docker compose -p heimevernet-test down -v
```

Siste fullstendige testkjøring før kodekvalitetsrefaktoreringen (24. november 2026): 74 integrasjonstester og 19 frontend-tester bestått. Etter refaktoreringen (repositories, enums, `Coordinate`, delvisvisning for kartpanelet, oversikt per rolle) ble integrasjonstestene kjørt på nytt 2. desember 2026: **92 av 92 bestått, 0 feilet** på Windows. Etter at flere enhetstester kom til, ga siste kjøring **103 av 103** integrasjonstester og **19 av 19** frontend-tester bestått (se tabellen under).

| Testfil | Hva testes |
| --- | --- |
| `ErModellTests` | Tabellene har kolonnene fra ER-diagrammet. Oppslagsdata finnes, og hver behovstype har minst én ressurstype. Unik ForespørselID i Tildeling. Bruker kan ikke slettes når den eier data. Norske tegn og koordinater lagres uendret. CHECK-constraints stopper ugyldige statuser, negative antall, feil periode og ugyldige koordinater. Behovstyper er unike. En ressurs lagt inn med SQL har ingenting reservert. Loggen krever en eksisterende bruker og beholder radene når et behov slettes. |
| `WorkflowTests` | Hele flyten fra registrering til returnert. Dispatch kan ikke godkjenne egen ressurs, og avvisning krever begrunnelse. En uverifisert eller allerede forespurt ressurs kan ikke forespørres. Bare eier kan svare. Tildeling krever godtatt forespørsel. Fremdrift går ett steg om gangen. To samtidige forespørsler gir bare én vinner. Endret plassering krever ny verifisering. Ressurser med historikk kan ikke slettes. Feil rolle avvises. Hendelser kobles til behov. |
| `SeedingOgRegistreringTests` | Demodata gir én konto per rolle og kan kjøres flere ganger. Registrering lagrer navn og telefon. Man kan ikke gi seg selv Kriseledelse, Dispatch eller Verifisering. Bootstrap av admin krever riktig passord. |
| `ResourceAuthorizationTests` | Bare eieren med rollen Ressursleverandør kan endre en ressurs |
| `BrukerAdminTests` | Kriseledelsen kan endre navn, telefon og organisasjon (ikke e-post). Bruker uten data slettes, bruker med data deaktiveres og historikken beholdes. Deaktivert bruker kan aktiveres igjen. Ingen kan slette eller deaktivere seg selv. Handlingene krever Kriseledelse og antiforgery-token. |
| `PlaceGeocoderTests`, `DatabaseProviderConfigurationTests` | Stedsoppslag (grenser, hurtigbuffer, feil) og tilkoblingsoppsett |
| `KartOgTemaTests` | Riktig symbol per ressurstype, «Annet»-filteret, «Finn sted» (lokalt søk uten aksenter) og at temaknappen lagrer valget og bare sender til lokale adresser |
| `tests/Frontend/roller-og-tilgang` | Fire roller, at registrering bare tilbyr roller man kan velge selv, at menypunkter og knapper bare vises for rollene som har tilgang (og at kontrollerne sjekker det samme), og at videresending bare går til sider i appen |
| `tests/Frontend/kart-og-skjema` | «Annen type …» i skjemaene, symboler for ressurstypene, og at `kart.js` tegner markørene serveren har laget og fyller ut koordinatene ved klikk (kjørt i en liten falsk nettleser) |
| `tests/Frontend/utseende-og-tilgjengelighet` | Hopp til innhold, aria-current, tastaturfokus, klikkflater på minst 44 px, alt-tekst på bilder, tema med cookie og kontrast i mørk modus |

### Enhetstesting (Unit Testing)

Vi har gjennomført automatiserte enhetstester med xUnit for å kontrollere at enkeltfunksjoner i applikasjonen fungerer som forventet. Formålet er å oppdage feil tidlig og kontrollere funksjonalitet uten å måtte teste hele systemet.

Eksempler på tester:

- **ResourceAuthorizationTests:** Tester tilgangsregler for ressurser, blant annet at bare eieren med riktig rolle kan endre en ressurs.
- **PlaceGeocoderTests:** Tester stedsoppslag, koordinater og feilhåndtering ved hjelp av simulerte HTTP-svar.
- **KartOgTemaTests:** Inneholder tester av kartikoner og temafunksjonalitet.
- **DatabaseProviderConfigurationTests:** Kontrollerer databasekonfigurasjon og håndtering av ulike oppsett.

Testprosjektet (`MariaDbIntegrationTests`) inneholder to typer tester:

- **Ekte enhetstester (uten database):** `DomainUnitTests` (avstand/haversine og parsing i `Coordinate`, stabile enum-verdier, tilgjengelighetsperiode), `ResourceAuthorizationTests`, deler av `DatabaseProviderConfigurationTests` og geokodertestene med simulerte HTTP-svar.
- **Integrasjonstester (mot MariaDB):** `ErModellTests`, `WorkflowTests`, `SeedingOgRegistreringTests`, `BrukerAdminTests` og `KartOgTemaTests`, som bruker en egen testdatabase.

Antall bestått/feilet i en gitt kjøring skal dokumenteres etter at testene er kjørt på nytt (se over).

Enhetstestingen bidrar til å sikre at sentrale funksjoner fungerer som forventet, og gjør det enklere å oppdage feil ved videreutvikling.

### Systemtest (gjennomført i nettleser, Playwright mot MariaDB)

| # | Scenario | Forventet | Resultat |
| --- | --- | --- | --- |
| 1 | Ny bruker registrerer seg | Kan bare velge Ressursleverandør/Offentlig aktør, og navn og telefon lagres | OK |
| 2 | Offentlig aktør melder akutt transportbehov, knytter det til «Flom i Glomma» og klikker i kartet | Behovet lagres med koordinater og vises på oversikten | OK |
| 3 | Ressursleverandør registrerer «Minibuss 9 seter» med kartpunkt | Status «venter på verifisering», ikke synlig for dispatch | OK |
| 4 | Dispatch godkjenner minibussen | Status «tilgjengelig», rad i Verifisering | OK |
| 5 | Dispatch åpner transportbehovet | Minibussen vises som passende ressurs (Transport → Kjøretøy) | OK |
| 6 | Dispatch sender forespørsel, eieren godtar, dispatch tildeler | Forespørsel «godtatt», tildeling «bekreftet», ressurs «tildelt» | OK |
| 7 | Dispatch setter på vei → fremme → fullført | Ressurs «i bruk» og deretter «returnert», Tildeling.Fullført satt | OK |
| 8 | Kriseledelse oppretter hendelsen «Strømbrudd i Hamar» og gir en ny bruker rollen Dispatch-team | Hendelse lagret, og rollen endres i BrukerRolle | OK |

### Sikkerhetstest

| # | Scenario | Forventet | Resultat |
| --- | --- | --- | --- |
| 1 | Ikke innlogget åpner `/Home/Dashboard` | Sendes til innlogging (302 → `/Account/Login`) | OK |
| 2 | Offentlig aktør åpner `/Admin/Index` | Ingen tilgang (302 → `/Account/AccessDenied`) | OK |
| 3 | Offentlig aktør sender POST til `/Operations/Verify` uten token | Avvist, og ingen endring i databasen | OK |
| 4 | Registrering med rollen Kriseledelse sendt direkte (forbi nedtrekkslisten) | Avvist på serveren, ingen bruker lagres | OK (automatisk test) |
| 5 | Ressursleverandør prøver å svare på en forespørsel om en annens ressurs | Avvist | OK (automatisk test) |

### Brukervennlighetstest

Protokoll for brukervennlighetstesten (resultater er ikke registrert ennå, og vi oppgir ikke tall vi ikke har målt). Bruk demokontoene og ikke forklar fremgangsmåten på forhånd:

1. Som offentlig aktør: meld et behov og plasser det i kartet.
2. Som ressursleverandør: registrer en ressurs og finn den igjen i listen.
3. Som dispatch: finn en passende ressurs til et behov og send forespørsel.
4. Gjør en ugyldig innsending (f.eks. uten kartpunkt) og rett feilen.
5. Gjenta oppgave 1 på mobil eller smal skjerm.

Noter for hver oppgave om den ble fullført, tidsbruk, hvor deltakeren nølte og hvilke feil som ble gjort. *Resultatene fylles inn av gruppen når testen er gjennomført.*

### Resultater fra siste kjøring

*Dato, maskin og antall bestått/feilet:*

| Kommando | Dato | Resultat |
| --- | --- | --- |
| `docker compose -p heimevernet-test --profile integration run --build --rm mariadb-integration-tests` | 2. des. 2026, Windows + Docker Desktop, .NET 10 SDK-image | 92 bestått, 0 feilet, 0 hoppet over (61 s) |
| `dotnet test` mot MariaDB 10.11 (main etter PR #35, med Kanishkas nye enhetstester) | 2. des. 2026, Linux | 103 bestått, 0 feilet |
| `node --test tests/Frontend/*.test.cjs` | 2. des. 2026, Linux | 19 bestått, 0 feilet |
| `dotnet ef migrations has-pending-model-changes` | 2. des. 2026, Linux | Ingen endringer mangler migrasjon |
| Oppstart på tom database med demodata | 2. des. 2026, Linux | Starter uten feil |

## Bidragsytere

| GitHub-brukernavn (og git-navn) | Fullt navn |
| --- | --- |
| `EivindBenzo` (Eivind Benzo, Eivind Bentsen) | Eivind Bentsen |
| `helenegudbrandsen` (Helene Fallås Gudbrandsen) | Helene Fallås Gudbrandsen |
| `kanishka-kai` (Kanishka Naseri) | Kanishka Naseri |
| `lykke230` | Lykke Michelle Ree Johansen |
| `MStavrum` (marius) | Marius Osnes Stavrum |
| `oliverjos-code` (Oliver) | Oliver Jøssang |

Hvem som har gjort hva kan ses i commit-historikken og i pull requests på GitHub.

## Arkitektur etter kodekvalitetsrefaktoreringen

- **Navn i koden:** Tabeller og felt har norske navn, og statusverdiene lagres som norsk tekst i databasen, slik at koden samsvarer med ER-modellen, databasen og rapporten. Klasser og metoder vi har laget utover datamodellen (enums, repositories, tjenester), har engelske navn. Skillet er bevisst, så det ikke blir tilfeldig blanding.
- **Enums** (`Models/Enums.cs`) erstatter tekststatuser. Databasen lagrer fortsatt de samme tekstverdiene via `DbValueConverter`, så ingen migrering trengs.
- **`Coordinate`** (`Models/Coordinate.cs`) er én felles struct for breddegrad/lengdegrad, med haversine-avstand.
- **Repositories** (`Repositories/*`) samler databasespørringer for oversikt, hendelser, ressurser, behov og brukere. Transaksjonene ligger fortsatt i `WorkflowService`.
- **Oversikt per rolle** (`Services/Overview/*`) har én byggeklasse per rolle, med egne delvisvisninger (`Views/Account/_Overview*.cshtml`).
- **Kartpanel** lages av `Views/Shared/_MapPanel.cshtml`, ikke HTML i kontrolleren.
- Valideringsattributter og `ModelState.IsValid` brukes i kontrollerne. Stedssøk bruker datasettet i `wwwroot/data/norway-localities`.
- Modeller som ikke endres etter opprettelse bruker `init`. Entiteter som `WorkflowService` oppdaterer (f.eks. `Ressurs.Status`, `ReservertAntall`) beholder `set`.

## Dokumentasjon i koden

Klassene og metodene som bærer logikken, har XML-kommentarer (`///`) på norsk som forklarer hva de gjør og hvorfor:

- `Data/AppDbContext.cs` forklarer hver tabell og kardinalitet
- `Services/WorkflowService.cs` forklarer reglene for hver overgang
- `Models/Entities/*` forklarer hva hver tabell betyr
- Controllerne forklarer tilgangsstyringen

## Bruk av KI

KI ble brukt som støtteverktøy. Gruppen leser, tester og forklarer koden før den committes.

| Verktøy | Brukt til |
| --- | --- |
| GitHub Copilot | Første prototype og videreutvikling på `oliver-branch`: kartarbeidsflate, ikoner, tema, stedssøk, Identity og roller, arbeidsflyt, demodata, Docker/MariaDB og tester |
| Claude (Anthropic) | Ombygging av databasen til ER-diagrammet fra rapporten (norske navn og statuser, senere utvidet til 14 tabeller), ny migrasjon, tilpasning av tjenester, kontrollere og sider, skjemaet «Meld behov» med kart, hendelser, strammere rolleregistrering, lokal Leaflet, nye integrasjonstester og denne README-en |

Eksempler på prompts:

- «Gå gjennom prototypen og sammenlign den med ER-diagrammet og kravene.»
- «Bygg om databasen slik at UML/ER-diagrammet fungerer som database, men behold designet fra oliver-branch.»
- «Test hele flyten i nettleseren for hver rolle og ta skjermbilder.»

Fra den første prototypen (GitHub Copilot):

- «Lag en ASP.NET Core MVC-løsning med GET/POST for hendelsesskjema.»
- «Se på Marius-branchen og kombiner Entity Framework med skjema- og kartdesignet, slik at informasjonen faktisk lagres.»
- «La kartet starte i Kristiansand og lag en side som viser lagret informasjon.»
- «Legg til ressurstype og ressursnavn fra Marius-branchen»

Før større endringer ble det laget en backup-branch (`backup/oliver-before-resource-map-2026-09-28`) slik at endringene kunne rulles tilbake.

Alle endringer er bygget og testet (se tallene over) før de ble gitt til gruppen. KI-generert kode kan inneholde feil, og gruppen må gjennomgå den selv.

## Kjøre i Visual Studio

1. Åpne `HeimevernetInnlevering1.sln` (krever Visual Studio 2026 eller nyere med .NET 10 SDK; Community fungerer).
2. Start databasen: `docker compose -f docker-compose.vs.yml up -d` (Docker Desktop må kjøre).
3. Velg profilen **Beredskapsportalen** og trykk F5. Appen åpnes på http://localhost:5080 med demokontoer.

Tilkoblingen ligger i `Properties/launchSettings.json` og gjelder bare lokal utvikling.
