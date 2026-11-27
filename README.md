MemoSphere

MI-támogatású tanulási asszisztens és jegyzetelő szoftver. A jegyzeteidből és importált PDF-eidből automatikusan kérdéseket generál, a kifejtős válaszaidat szemantikusan értékeli, és adaptív módon azokra a témákra irányítja a gyakorlást, ahol a legtöbbet hibázol.

A projekt a Pannon Egyetem Műszaki Informatikai Karán, programtervező informatikus BSc szakon készült szakdolgozat (Tanulást segítő jegyzetelő és kérdésgeneráló szoftver) gyakorlati része.

Szerző: Hunyadvári Márk · Témavezető: Orosz Ákos · 2026

Miért készült?

A passzív tanulás (jegyzetek újraolvasása) kevéssé hatékony. A bizonyítottan jobban működő aktív felidézéshez és elosztott ismétléshez viszont rengeteg tanulókártyát és kérdést kellene kézzel összeállítani. A MemoSphere ezt a munkát automatizálja, és a jegyzetelést, a kérdésgenerálást és a gyakorlást egyetlen felületen egyesíti.

Főbb funkciók
Jegyzetelés Markdown és LaTeX szintaxissal, valós idejű előnézettel (WebView2)
Tantárgy → témakör → jegyzet hierarchia
PDF import szövegkinyeréssel
Automatikus kérdésgenerálás a jegyzetekből (Google Gemini API):
feleletválasztós,
eldöntendő (igaz/hamis),
kifejtős kérdések
Szemantikus válaszértékelés kifejtős kérdéseknél: a modell a forrásjegyzet alapján bírálja el a szabad szöveges választ
Adaptív gyakorlás: a korábbi hibák és sikerek alapján súlyozott kérdéskiválasztás
Export / import JSON formátumban
JWT alapú hitelesítés és hálózati hibatűrés (exponenciális visszalépés)
Architektúra

Háromrétegű, elosztott kliens–szerver felépítés, a Clean Architecture elveit követve:

Réteg	Technológia
Kliens	C#, .NET 9, WPF, MVVM, WebView2
Háttérrendszer	ASP.NET Core REST API
Adatelérés	Entity Framework Core
Adatbázis	PostgreSQL
Üzemeltetés	Docker, Docker Compose
MI	Google Gemini API
CI	GitHub Actions
Mappaszerkezet
MemoSphere.sln
├── MemoSphere/        # WPF kliens (nézetek, ViewModelek, szolgáltatások)
├── MemoSphere.Api/    # ASP.NET Core REST API, Dockerfile
├── MemoSphere.Core/   # Domain modellek, interfészek
├── Data/              # EF Core, repository-k, GeminiService
├── MemoSphere.Tests/  # Egységtesztek
└── docker-compose.yml # API + PostgreSQL
Követelmények
Docker és Docker Compose (a háttérrendszerhez)
.NET 9 SDK (a kliens építéséhez és a tesztekhez)
Windows és a WebView2 Runtime (a WPF kliens miatt)
Google Gemini API-kulcs (Google AI Studio)
Telepítés és indítás
1. Környezeti változók

A projekt gyökerében hozz létre egy .env fájlt (a fájl a .gitignore miatt nem kerül verziókezelésbe):

env
DB_USER=memosphere
DB_PASSWORD=egy_eros_jelszo
DB_NAME=memosphere
GEMINI_API_KEY=a_te_gemini_api_kulcsod
JWT_SECRET_KEY=legalabb_32_karakteres_titkos_kulcs

Ha valamelyik változó hiányzik, a docker compose hibaüzenettel leáll.

2. Háttérrendszer indítása (API + adatbázis)
bash
docker compose up -d
Az adatbázis (PostgreSQL 18) csak a helyi gépről érhető el (127.0.0.1:5432).
Az API a http://localhost:5000 címen fut.
Az adatbázis-migrációk automatikusan lefutnak, és az API csak azután indul el, hogy az adatbázis egészségügyi ellenőrzése (healthcheck) sikeres.
Fejlesztői módban a Swagger felület elérhető: http://localhost:5000/swagger.

Leállítás: docker compose down (az adatok a pgdata kötetben megmaradnak).

3. Kliens indítása

A kliens az API-t a http://localhost:5000/ címen várja.

bash
dotnet run --project MemoSphere

Vagy nyisd meg a MemoSphere.sln fájlt Visual Studióban, és indítsd a MemoSphere projektet.

Tesztelés

Az egységtesztek (ViewModel, GeminiService, UnitOfWork) valódi hálózati hívás és API-kulcs nélkül, helyettesített HttpClient-tel futnak. A GitHub Actions (.github/workflows/ci-cd.yml) minden push-nál automatikusan lefuttatja őket.

bash
dotnet test
Ismert korlátok
A jegyzetek feldolgozásra a Google Gemini API-hoz kerülnek, ezért a szoftver bizalmas anyagokhoz nem alkalmas.
A generált kérdések minőségét nem ellenőrzi automatikus lépés, ezért a kérdések szerkeszthetők és törölhetők.
A jelenlegi változat önüzemeltetett, a telepítő saját API-kulcsával működik. Kvótakezelés és felhasználónkénti limit nincs.
A kliens az API címét jelenleg fixen http://localhost:5000/ értékre állítja.