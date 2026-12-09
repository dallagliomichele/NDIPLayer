# NDIPlayer · modulo Companion 1.2.2

Per **Companion 5.1.2**, runtime Node 26. Richiede NDIPlayer 0.11.0 o successivo; consigliata la 0.11.1. I comandi PLAY e PAUSE richiedono la versione di NDIPlayer con i controlli video: con versioni precedenti rispondono ERR.

## Installazione

1. In Companion apri **Modules â†’ Import module package** e scegli `ndiplayer-1.2.2.tgz` senza scompattarlo.
2. In **Connections** aggiungi **NDIPlayer**, versione **1.2.2**.
3. Imposta l'IP del PC con NDIPlayer e la porta TCP **51235**, oppure la porta scelta nell'app. Sullo stesso PC usa `127.0.0.1`.
4. In NDIPlayer abilita **Comandi Companion…**. Per GO, clear, PLAY e PAUSE, avvia prima Program nell'app.
5. In **Presets** scegli la connessione e trascina i 35 pulsanti sulle pagine: Navigazione, Program, Tastierino e Informazioni TCP.

È un modulo privato importabile, non una pubblicazione nello store Bitfocus. Il pacchetto include le dipendenze: non serve installare Node o npm per importarlo.

Riferimento: [documentazione ufficiale di importazione](https://github.com/bitfocus/companion/blob/main/docs/user-guide/3_config/modules.md).

## Pulsanti pronti

- PREV / NEXT, BLOCCO PREV / BLOCCO NEXT: preparano solo Preview.
- SELECT NUMERO: nell'azione cambia il campo Numero, predefinito 1. Rispetta la numerazione del blocco attivo.
- 0–9, BACKSPACE, CANCEL, ENTER PREVIEW: componi il numero, poi ENTER seleziona il file in Preview.
- GO: manda la selezione in Program. SELECT ed ENTER non eseguono GO automaticamente.
- CLEAR FADE: usa Clear Esc ms dell'app. CLEAR CUT: clear immediato. Lasciano NDI acceso e Preview invariata.
- PLAY / PAUSE: riprendono o fermano il video in onda nel Program (video e audio); la Preview si controlla dall'app. Senza un video in Program rispondono ERR. PLAY su un video terminato senza Loop lo riavvia dall'inizio; PAUSE su un video terminato risponde OK senza effetti.
- NUMERO: numero composto restituito dall'ultima conferma TCP.
- TCP: collegamento verde; ultimo errore rosso. Gli altri pulsanti diventano grigi quando scollegati.

## Variabili

`connection`, `number`, `last_response`, `last_command`, `last_error`, `last_selected_number`, `last_block`, `preview_asset_title`, `preview_asset_number`, `program_asset_title`, `program_asset_number`, `video_state`, `video_countdown`, `video_remaining_seconds`.

`number` è il numero composto con il tastierino Companion, aggiornato dalle conferme TCP e azzerato dopo SELECT/ENTER/CANCEL; non indica il numero dell'asset in onda. Per quest'ultimo usa `program_asset_number` (per l'elemento selezionato in Preview usa `preview_asset_number`). `last_selected_number` è il numero dell'ultimo SELECT confermato. `?` significa dato non noto, ad esempio dopo una riconnessione. Gli interventi nell'app o da altri controller non vengono trasmessi spontaneamente al modulo: lo stato degli asset e il countdown video sono interrogati ogni 500 ms. Un socket collegato non conferma che Program NDI sia avviato o ricevuto da WATCHOUT.

Le variabili asset sono aggiornate interrogando NDIPlayer: Preview indica l'elemento selezionato e Program gli elementi attualmente inviati. I titoli usano il nome del file; i numeri sono quelli del blocco attivo e restano stringhe per conservare gli zeri iniziali. Durante una dissolvenza, Program unisce i titoli e i numeri con ` + `; `—` indica un contributore senza numero. Valore vuoto indica che non c'è un asset o un numero assegnato; `?` indica stato non disponibile. Servono le versioni dell'app che supportano `ASSET_STATUS`.

Le notifiche in uscita da NDIPlayer verso Companion restano separate: il modulo usa solo la porta dei comandi in ingresso. Per comandare il programma non servono le due stringhe delle notifiche.

I comandi sono serializzati aspettando la risposta. Il modulo si ricollega automaticamente, senza conservare comandi offline e senza ripetere comandi dopo interruzioni o timeout. Se cade la connessione dopo GO, verifica l'esito nell'app prima di ripeterlo. Coda massima: 32 comandi. Attesa risposta predefinita: 20 secondi.

## Sviluppo

Node 26 e npm: dalla radice del repository, `./build-companion.ps1` esegue test, bump patch predefinito, packaging e verifica. Usa `--minor`, `--major` o `--no-bump` per scegliere l'incremento. In alternativa, i singoli comandi npm sono disponibili per lo sviluppo senza incremento automatico.

Prove di integrazione su Windows: dopo la compilazione di NDIPlayer e del pacchetto, esegui `test-integration.ps1`. Verifica sia il sorgente sia il codice contenuto nel .tgz contro il ricevitore TCP di NDIPlayer, con un mittente video simulato. Sono passati 15 test, senza invii a WATCHOUT.

## Video Program e versione

Con una versione di NDIPlayer che supporta `VIDEO_STATUS` e `RESTART`, il modulo espone le variabili `video_state`, `video_countdown` e `video_remaining_seconds` e i feedback video in riproduzione, in pausa e terminato. I preset PLAY e PAUSE evidenziano lo stato; RESTART riparte mantenendo lo stato di pausa. Il countdown indica il tempo alla fine o al prossimo loop, tenendo conto della velocita. `?` indica un valore non disponibile. Con versioni precedenti dell'app lo stato video rimane sconosciuto.

La versione del modulo è indipendente da quella dell'app ed è definita in `companion-module-ndiplayer/VERSION`. `npm run version:patch`, `version:minor` o `version:major` aggiornano il file e sincronizzano package, lockfile e manifest. Anche `npm run package` e `npm run check` sincronizzano i metadati dal file VERSION.

## TAKE, flusso NDI e toggle video

Con l'app aggiornata, il preset GO mostra TAKE e diventa rosso quando Program è attivo e la selezione Preview è valida; un numero non confermato o un richiamo errato lo disabilita. Il feedback `take_ready` è disponibile anche per pulsanti già configurati.

I nuovi preset NDI ON, NDI OFF e NDI ON/OFF avviano, arrestano o invertono il flusso Program. ON e OFF sono idempotenti. I feedback a due colori `ndi_program` e `ndi_preview` leggono lo stato dei rispettivi flussi: verde se attivi, rosso se arrestati, grigio quando lo stato non è disponibile. I colori attivo/arrestato sono personalizzabili. Il preset NDI PREVIEW mostra lo stato del flusso Preview; il flusso Preview resta indipendente. L'arresto esegue il clear trasparente finale come il pulsante nell'app.

PLAY/PAUSE alterna riproduzione e pausa del video Program; verde indica riproduzione, giallo pausa, rosso fine video. Alla fine riparte dall'inizio del tratto impostato. Senza video restituisce ERR.

Il modulo interroga `CONTROL_STATUS` ogni 500 ms (`OK CONTROL_STATUS <program 0/1> <take 0/1> <preview 0/1>`). Le variabili `ndi_enabled`, `preview_ndi_enabled` e `take_ready` valgono `1`, `0` oppure `?` se lo stato non è disponibile. Le versioni precedenti dell'app mantengono disponibili le altre funzioni, ma richiedono l'aggiornamento per i nuovi comandi `NDI_START`, `NDI_STOP`, `NDI_TOGGLE` e `PLAY_PAUSE`. I vecchi feedback Program attivo/arrestato vengono convertiti automaticamente nel nuovo feedback a due colori. Con una versione precedente dell’app che espone soltanto Program, Preview resta grigio.

Con NDIPlayer 0.14.4 o successivo, il preset **PRIMO PIANO** attiva la casella **Sempre in primo piano** e richiama la finestra anche se ridotta a icona. Puoi premerlo più volte. **PRIMO PIANO OFF** disattiva la casella. Entrambi funzionano anche a flussi NDI spenti.

I preset PREVIEW NDI ON, PREVIEW NDI OFF e PREVIEW NDI ON/OFF controllano il flusso Preview con i comandi `NDI_PREVIEW_START`, `NDI_PREVIEW_STOP` e `NDI_PREVIEW_TOGGLE`. Usano il feedback Preview a due colori. ON e OFF sono idempotenti; il Program continua senza interruzioni.
