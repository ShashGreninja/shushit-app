# Research papers we can build on

Collected 2026-12-24. The "What we could build" column and the sizes (S, M, L for one developer) are our own judgement, not the papers' claims.

**Checked** says how the numbers were confirmed:
- **Text**: the main figures were found in the paper's own text. The papers were searched, not read cover to cover.
- **Abstract**: only the abstract page was read.
- **Once**: read once through a page-reading tool. Check again before quoting in public.

Most of this evidence comes from Android phones. No peer-reviewed user study of Windows app permissions was found.

## Cookie banners and the browser extension

| Paper | What it found | What we could build | Size | Checked |
|---|---|---|---|---|
| [Automated Large-Scale Analysis of Cookie Notice Compliance](https://usenix.org/system/files/usenixsecurity24-bouhoula.pdf), Bouhoula and others, USENIX Security 2024 | 97,000 sites popular in the EU. 65.4% of those offering a reject option likely still collected data after a "no" | Check which cookies appear after rejecting. Report "refused" and "obeyed" separately | M | Text |
| [Automating Cookie Consent and GDPR Violation Detection](https://www.usenix.org/conference/usenixsecurity22/presentation/bollinger), Bollinger and others, USENIX Security 2022 | A browser extension sorted cookies by purpose with 84.4% accuracy, and removed about 90% of the privacy-invasive ones on 100 sites without significantly breaking them | Delete tracking cookies when a site ignores the rejection | M | Abstract |
| [Websites' Global Privacy Control Compliance](https://www.usenix.org/system/files/usenixsecurity25-hausladen.pdf), Hausladen and others, USENIX Security 2025 | 11,708 sites. Of those covered by California's law that show a readable opt-out status, 43 to 45% fully honoured the signal | Send the signal, but never promise it works | S | Text |
| [Intractable Cookie Crumbs](https://petsymposium.org/popets/2025/popets-2025-0138.php), Rasaii and others, PoPETs 2025 | The signal cut one hard-to-avoid kind of tracking cookie by 30%, and rejecting banners cut up to a further 32% on later visits | Use both together | S | Abstract |
| [Thou Shalt Not Reject](https://arxiv.org/pdf/2310.01108), Rasaii and others, IMC 2023 | 45,000 sites. Accept-or-pay sites sent 42 times more tracking cookies than ordinary banner sites | Rethink accepting these walls by default | S | Text |

## Deciding and recommending

| Paper | What it found | What we could build | Size | Checked |
|---|---|---|---|---|
| [Follow My Recommendations](https://files.usenix.org/s3fs-public/cdn/soups2016-paper-liu.pdf), Liu and others, SOUPS 2016 | 72 people. A few questions picked a privacy profile. 78.7% of its recommendations were accepted (196 of 249) and 5.1% were changed later | A few setup questions, then every recommendation on one screen | S | Text |
| [Contextualizing Privacy Decisions](https://blues.cs.berkeley.edu/wp-content/uploads/2018/01/chi18-android.pdf), Wijesekera and others, CHI 2018 | 37 people. Asking once per app matched what people wanted 80% of the time. Looking at the situation matched 90% live, half the errors | Consider whether the app was in use at the time, not just its kind | M | Text |
| [Don't Interrupt Me](https://www.ndss-symposium.org/wp-content/uploads/2024-108-paper.pdf), Harbach and others, NDSS 2024 | Chrome makes unwanted prompts quieter: over 20 million desktop prompts, over 99% precision. 84% of 13,100 people found it at least moderately helpful | A quiet level between an alert and silence. Their model was trained on users' data, which our promise rules out, so use simple rules | S | Text |
| [Can LLMs Make (Personalized) Access Control Decisions?](https://arxiv.org/html/2511.20284), Groschupp and others, preprint 2025 | 307 people. The best model matched individuals 70.4% of the time, and allowed things they had denied in 10.4% of cases | Let AI draft app descriptions for a person to check. Never let it decide | S | Once |

## Knowing what an app is

| Paper | What it found | What we could build | Size | Checked |
|---|---|---|---|---|
| [Checking App Behavior Against App Descriptions](https://www.st.cs.uni-saarland.de/chabada/CHABADA.pdf), Gorla and others, ICSE 2014 | 22,521 Android apps. Grouping apps by what they say they do caught 56% of malware, against 47% with store categories and 24% with no groups | Give each app a few function tags, such as "voice chat" and "screen recording", instead of one kind | M | Text |
| [Exploring the Long Tail of (Malicious) Software Downloads](https://documents.trendmicro.com/assets/wp/wp-exploring-the-long-tail.pdf), Rahbarinia and others, DSN 2017 | 1.79 million files. Over 83% could not be classified as good or bad. Readable rules made 2.3 times more labels possible | Identify by signer, folder and parent program before the name. Say "we don't know" when we don't | M | Text |
| [A Study of Application Sandbox Policies in Linux](https://par.nsf.gov/servlets/purl/10356733), Dunlap and others, SACMAT 2022 | 283 Linux apps. 30.2% changed their permissions within ten months | On Linux, start by listing what apps say they can use, and check again after updates | M | Text |

## Alerts and reports

| Paper | What it found | What we could build | Size | Checked |
|---|---|---|---|---|
| [Your Location has been Shared 5,398 Times!](https://cs.uwaterloo.ca/~brecht/courses/854-IoT-2016/readings/hci/MobileAppPrivacyNudging_CHI2015.pdf), Almuhimedi and others, CHI 2015 | 23 people. Nudges made 95% review their permissions and 58% restrict more. A repeat four days later worked less well | Weekly summary: real counts, one action, and never repeat something already decided | S | Text |
| [Tuning Out Security Warnings](https://aisel.aisnet.org/misq/vol42/iss2/3), Vance and others, MIS Quarterly 2018 | Attention to repeated warnings fades. Changing how they look slows that | Few alerts, not all identical | S | Abstract |
| [Somebody's Watching Me?](https://people.csail.mit.edu/dtl/pdf/portnoff-webcam.pdf), Portnoff and others, CHI 2015 | 45% of people working at a laptop noticed the webcam light. A large on-screen symbol raised that to 93% | A brief on-screen symbol when the camera is used unexpectedly | S | Text |
| [Are You Really Muted?](https://ar5iv.labs.arxiv.org/html/2204.06128), Yang and others, PoPETs 2022 | Webex kept sampling the microphone while muted. Windows' records show when a device was open, not whether sound was read | Say "had the microphone open", not "listened" | S | Once |
| [Transparency or Information Overload?](https://ndss-symposium.org/wp-content/uploads/2025-81-paper.pdf), Wu and others, NDSS 2025 | 20 interviews about Apple's privacy report. Lists of network activity overwhelmed people | Keep network data out of the summary | S | Text |

## Family mode

| Paper | What it found | What we could build | Size | Checked |
|---|---|---|---|---|
| [Zero Knowledge (About) Encryption](https://www.usenix.org/system/files/conference/usenixsecurity26/sec26_prepub_scarlata.pdf), Scarlata and others, USENIX Security 2026 | 25 attacks on three password managers with over 60 million users, assuming a hostile server | Pair devices in person with a QR code, and sign the rules and the member list | L | Text |
| ["A Stalker's Paradise"](https://classes.cs.uchicago.edu/archive/2020/winter/20370-1/readings/Stalkers.pdf), Freed and others, CHI 2018 | 89 people. Abusers mostly use ordinary tools, including parental-control apps | An abuse review before launch. No remote view of activity, a visible manager, and a way to leave | M | Text |
| [Family app-permission study](https://arxiv.org/html/2306.02289v4), Akter and others, SOUPS 2023 | 101 people over four weeks. 38% of those interviewed felt their own privacy was violated | Supports sharing rules only, never activity | S | Once |

## What to do first **[Proposed]**

1. **Function tags instead of one kind per app.** Improves the current scanner straight away.
2. **Identify by signer first,** and say plainly when we don't know.
3. **Cookie protection in three layers:** reject, send the opt-out signal, then delete what still appears.
4. **Alert rules:** rare, easy to notice, never repeated for something already decided.
5. **A few setup questions,** then every recommendation on one screen.

## Where it disagrees with our plan

- **"Accept, then wipe" for accept-or-pay walls.** Wiping can't undo data already sent, and these sites track far more. Ask first, or make it opt-in.
- **Rules by broad kind of app.** Better than nothing, but finer groups worked better. Of the oddest apps that study checked by hand, 61% were harmless, so say "unusual", never "suspicious".
- **One fixed answer per app.** It was wrong about one time in five.
- **"Refused" in the weekly summary.** Many sites ignore a refusal, so the wording must not promise more than we checked.

## Nothing solid found

- Whether weekly summaries work. Ours is a guess, so test it.
- Detecting unexpected screen capture on a desktop.
- AI explaining unknown programs to ordinary people.
