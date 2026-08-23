<h1 align="center">Čovječe, ne ljuti se - sa sustavom karata</h1>

<p align="center">
  Računalna izvedba klasične društvene igre „Čovječe, ne ljuti se", proširena špilom karata,
  <br>za do četiri igrača na jednom računalu ili preko lokalne mreže.
</p>

<p align="center">
  <img src="docs/sucelje.png" width="840" alt="Sučelje igre tijekom partije">
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Unity-6000.3.1f1-000000?logo=unity&logoColor=white" alt="Unity">
  <img src="https://img.shields.io/badge/jezik-C%23-239120?logo=csharp&logoColor=white" alt="C#">
  <img src="https://img.shields.io/badge/mre%C5%BEa-Netcode%20for%20GameObjects-2196F3" alt="Netcode for GameObjects">
  <img src="https://img.shields.io/badge/platforma-Windows-0078D6?logo=windows&logoColor=white" alt="Windows">
</p>

---

## O igri

Klasična „Čovječe, ne ljuti se" gotovo u cijelosti ovisi o sreći - igrač rijetko donosi stvarnu
odluku. Ovaj projekt proširuje igru **špilom karata** koje mijenjaju bacanje kocke, smjer kretanja
ili položaj pijuna, pa igrač u svakom krugu dobiva nekoliko pravih odluka, uz zadržan prepoznatljiv
tijek izvorne igre.

Težište projekta je **mrežni sloj** s modelom **autoritativnoga poslužitelja**: jedno računalo
donosi sve odluke (bacanje kocke, izvlačenje karata), a ostala ih preuzimaju, čime stanje igre kod
svih igrača ostaje usklađeno. Preko mreže putuju **naredbe, a ne položaji**.

> Izrađeno kao završni rad na Tehničkom veleučilištu u Zagrebu.

## Značajke

- 🎲 Klasična pravila „Čovječe, ne ljuti se" za 2–4 igrača
- 🃏 Sustav karata razvrstanih u četiri razreda rijetkosti (obične, neobične, rijetke, legendarne)
- 🌐 Igra preko lokalne mreže (autoritativni poslužitelj, imenovane poruke)
- 🖥️ Igra na jednom računalu (svi igrači na istom ekranu)
- ⚙️ Postavke prije partije: duljina staze, broj pijuna, imena igrača
- 🎨 Proceduralno generirani pijuni i kocka; stripovski 2D izgled
- 🔊 Proceduralni zvuk

## Slike

|  |  |
|:--:|:--:|
| **Predvorje** | **Ploča** |
| <img src="docs/predvorje.png" width="400"> | <img src="docs/ploca.png" width="400"> |
| **Kartice u ruci** | **Zaslon pobjednika** |
| <img src="docs/kartice.png" width="400"> | <img src="docs/pobjeda.png" width="400"> |

Pijuni i kocka nisu uvezeni modeli, nego se njihove mrežice **generiraju u kodu** pri pokretanju:

<p align="center">
  <img src="docs/pijun.png" width="360" alt="Proceduralno generiran pijun">
  <img src="docs/kocka.png" width="360" alt="Proceduralno generirana kocka">
</p>

## Kako pokrenuti

**Gotova igra (Windows)**
1. Preuzmi i raspakiraj mapu s buildom.
2. Pokreni `CovjeceNaljutiSe.exe` - Unity nije potreban.

**Iz izvornog koda**
1. Otvori projekt u Unityju (inačica **6000.3.1f1**).
2. Učitaj scenu `Assets/Scenes/gameScene.unity` i pritisni **Play**.

## Kako igrati

- **Na jednom računalu:** u predvorju odaberi **IGRAJ LOKALNO** - svi igrači igraju za istim ekranom.
- **Preko lokalne mreže:** jedno računalo odabere **HOSTAJ** i ostalima da svoju prikazanu **IP adresu i port**;
  ostali ih upišu i odaberu **SPOJI SE**, pa svaki upiše svoje ime na ekranu čekanja. Kad se spoje sva
  četiri igrača, domaćin pokreće partiju gumbom **POKRENI IGRU**.

Upravljanje kamerom: desni klik + povlačenje (rotacija), kotačić miša (zoom).

## Tehnologije

- **Unity 6000.3.1f1** (Universal Render Pipeline)
- **C#**
- **Netcode for GameObjects** - mrežni sloj (imenovane poruke umjesto mrežnih objekata)
- **TextMesh Pro**, **Cinemachine**
- **Unity Test Framework** - jedinični testovi pravila

## Sažetak

U ovom je radu izrađena računalna igra „Čovječe, ne ljuti se" proširena sustavom karata, namijenjena
igri za najviše četiri igrača preko lokalne mreže. Igra je razvijena u okruženju Unity. Težište rada
je mrežni sloj, koji se temelji na modelu autoritativnoga poslužitelja: jedno računalo donosi sve
odluke, a ostala ih preuzimaju, čime stanje igre kod svih igrača ostaje usklađeno. Opisani su model
ploče, tijek poteza, špil karata razvrstanih po rijetkosti te korisničko sučelje. Poseban je naglasak
na odvajanju pravila igre od prikaza, što je omogućilo izmjene sučelja bez zadiranja u logiku.

## Summary

This project is a computer implementation of the board game „Čovječe, ne ljuti se" (Ludo), extended
with a card system, playable by up to four players over a local area network. The game was built in
the Unity engine. The focus of the work is the networking layer, based on an authoritative-server
model: a single machine makes all decisions and the others apply them, keeping the game state
consistent across all players. Commands, not positions, travel over the network. Particular attention
is given to separating the game rules from their presentation, which allowed the interface to be
changed without touching the logic.
