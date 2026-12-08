# OrderFlow

Gestionale locale per prodotti e ordini. Il catalogo permette di aggiungere, cercare, modificare ed eliminare prodotti. Ogni ordine contiene uno o più prodotti, ciascuno con la propria quantità, e può essere completato o annullato. La dashboard mostra i totali, gli ordini in attesa, il fatturato degli ordini completati e l’elenco di tutti gli ordini, ordinabile per numero. Gli elenchi di ordini e prodotti mostrano cinque elementi per pagina.

## Avvio in Docker

Apri Docker Desktop. Apri un terminale in questa cartella e avvia i tre container.

```sh
docker compose up --build
```

Apri [OrderFlow](http://localhost:8080/). L'indirizzo è locale al tuo computer. Per fermare l'app premi Ctrl+C nel terminale. I database dei due servizi sono salvati in volumi Docker distinti e restano disponibili al successivo avvio.

## Avvio senza Docker

Servono l’SDK .NET 10 e Node.js 22.12 o successivo della serie 22. Usa tre terminali, ciascuno aperto nella cartella OrderFlow.

```sh
dotnet run --project services/Catalog -- --urls http://127.0.0.1:5081
```

```sh
dotnet run --project services/Orders -- --urls http://127.0.0.1:5082
```

```sh
cd frontend
npm ci
npm start
```

Apri [OrderFlow](http://localhost:8080/). Il proxy di Angular indirizza ogni richiesta al microservizio corrispondente. In Docker, lo stesso compito è svolto da Nginx.

## Primo ordine

1. Apri **Ordini** e seleziona **Notebook**, al prezzo di 12,90 €.
2. Inserisci la quantità **2**. Premi **Aggiungi prodotto** e scegli **Penna stilografica**, con quantità **1**.
3. Usa le frecce nel riquadro del prodotto per rivedere le righe dell’ordine. Controlla il totale di **34,30 €** e premi **Registra ordine**.
4. Premi **Conferma ordine** (icona di spunta) sull’ordine e torna in **Dashboard**. Il fatturato aumenta di 34,30 €.

Per modificare un ordine in attesa, premi la **matita**, aggiorna le righe e scegli **Salva modifiche**. Il cestino annulla l’ordine e lo lascia nello storico.

## Struttura del progetto

| Percorso | Contenuto |
| --- | --- |
| `frontend/src/app` | Interfaccia Angular, modelli TypeScript e chiamate HTTP |
| `services/Catalog` | API ASP.NET Core e database SQLite del catalogo |
| `services/Orders` | API ASP.NET Core, database SQLite e viste SQL degli ordini |
| `compose.yaml` | Avvio coordinato di Angular e dei due microservizi |
| `tests/test_schema.py` | Test SQLite in memoria |

### API REST

| Metodo | Endpoint | Operazione |
| --- | --- | --- |
| GET | `/api/products` | Elenco prodotti |
| GET | `/api/products/{id}` | Dettaglio prodotto |
| POST | `/api/products` | Creazione con `name` e `priceCents` |
| PUT | `/api/products/{id}` | Aggiornamento degli stessi campi |
| DELETE | `/api/products/{id}` | Eliminazione dal catalogo |
| GET | `/api/orders` | Storico ordini |
| GET | `/api/orders/{id}` | Dettaglio ordine |
| POST | `/api/orders` | Creazione con `items`, un elenco di righe con `productId` e `quantity` |
| PUT | `/api/orders/{id}` | Aggiornamento delle righe di un ordine in attesa con `items` |
| PATCH | `/api/orders/{id}/status` | Chiusura con `status` uguale a `completed` o `cancelled` |
| GET | `/api/dashboard` | Totali dalla vista SQL |

## Verifiche

```sh
python3 -m unittest discover -s tests -v
dotnet build services/Catalog
dotnet build services/Orders
(cd frontend && npm ci && npm run build)
```
