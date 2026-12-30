# Personal Parts Inventory

An app to keep track of your electronic components: what you have, how many, where they are, and which vendors sell them.

You run it on your own computer or home server with Docker. Your data stays in a Postgres database next to the app.

**What works today:** add, edit, search and remove parts, with a quantity in stock and any number of vendors per part (SKU, link, unit price). Import a list of parts from [TME](https://www.tme.eu) by part number, import your TME invoices, or scan the QR codes on TME bags with your phone. Print QR labels for your drawers, and scan them to see and recount what's inside. Create projects from a KiCad bill of materials. See how many of each project you can build, and what to order for the number you plan. Count similar parts as substitutes, such as the same capacitor from another maker. Build the boards step by step while the stock goes down.

## Run it

You need [Docker](https://docs.docker.com/get-started/get-docker/) with Compose.

```sh
git clone https://github.com/tomekmgr/personal-parts-inventory.git
cd personal-parts-inventory
docker compose up --build --detach
```

Open <http://localhost:8080>. The first start takes a few minutes, because it builds the app.

| To | Run |
| --- | --- |
| Stop the app and keep your data | `docker compose down` |
| Update to the latest version | `git pull`, then `docker compose up --build --detach` |
| Delete the app **and all your data** | `docker compose down --volumes` |

If port 8080 or 5433 is taken, create a file named `.env` next to `compose.yaml` and choose others:

```sh
PPI_PORT=8090
PPI_DB_PORT=5434
```

### Back up your data

The app backs up its database every night at 03:00 to the folder `backups`, next to `compose.yaml`. If your computer was off at that time, it does so when the app starts again. It restores each backup into a second, temporary database first, and only keeps it if that works. The last 30 backups are kept.

| To | Run |
| --- | --- |
| Back up now | `docker compose exec backup ppi-backup now` |
| List the backups | `docker compose exec backup ppi-backup list` |
| See what the last nights did | `docker compose logs backup` |

To go back to a backup, restore it and restart the app. This replaces everything that the app holds now:

```sh
docker compose exec backup ppi-backup restore ppi-2026-01-31_030000.dump
docker compose restart app
```

It backs up the current data first, so you can undo the restore in the same way. If the backup is damaged, nothing changes.

`docker compose ps` shows the backup service as `unhealthy` when the last good backup is older than 26 hours.

To change the settings, put them in the file `.env` next to `compose.yaml`, and run `docker compose up --detach`:

```sh
PPI_BACKUP_TIME=02:30
PPI_TIME_ZONE=Europe/London
PPI_BACKUP_KEEP=60
PPI_BACKUP_DIR=/mnt/other-disk/ppi
```

The backups are on the same disk as the app, unless you set `PPI_BACKUP_DIR` to a folder on another one. Do that, or copy them elsewhere from time to time, because a broken disk takes both. They contain your TME key.

### Run it on a home server

This is for a server that runs [Dokploy](https://dokploy.com), with a domain that only works in your home network. The app has no sign-in, so anyone who can open that domain can change your data. Don't make it public, for example through a tunnel.

1. In Dokploy, create a **Compose** service from this repository, and set the compose path to `./compose.dokploy.yaml`.
2. Under **Environment**, set a password for the database. Use only letters and digits:

   ```sh
   PPI_DB_PASSWORD=aLongRandomPassword123
   ```

   Postgres keeps the password from the first start, so changing it here later locks the app out.
3. Under **Domains**, add your domain, such as `ppi.example.com`, for the service `ppi-app` and container port `8080`. Turn on HTTPS, because phones only let the app use the camera over HTTPS.
4. Deploy. The first time takes a few minutes, because the server builds the app. After you change the domain, deploy again.

The app backs up its data every night to `../files/backups`, next to the folder where Dokploy keeps the code, so deployments don't delete it. The settings from [Back up your data](#back-up-your-data) go under **Environment**. To run the commands from there on the server, find the names of the containers with `docker ps --filter name=ppi-`, and use them like this:

```sh
docker exec name-of-the-ppi-backup-container ppi-backup list
```

To move your data from your computer, back it up there, and copy the file to the server. This replaces what the app on the server holds:

```sh
BACKUP=name-of-the-ppi-backup-container
docker cp ppi-2026-01-31_030000.dump $BACKUP:/backups/
docker exec $BACKUP ppi-backup restore ppi-2026-01-31_030000.dump
docker restart name-of-the-ppi-app-container
```

### Scan bags with your phone

TME prints a big QR code on each bag, with the part number and the quantity.

1. Open the app on your phone and choose **Scan**. Allow the camera, and point it at the code.
2. Check the number of pieces, and enter where you keep the part. If the bag isn't full anymore, enter how many are **already used**, and the app does the math.
3. Add it to the stock. The camera goes on with the next bag.

A part that you don't have yet is added with its details from TME, if you saved a TME key in **Settings**. Without a key, it only gets what the label says. If you scan a bag that you already added, the app warns you first.

The live camera needs HTTPS. Without it, take a photo of the label instead.

### Label your drawers

Print a QR code for each place where you keep parts, and scan it to see or count what's inside.

1. Give your parts a **Location**, such as `Drawer 3`. Parts with the same location are kept together, and upper and lower case don't matter.
2. On the parts list, choose **Locations**. Select the labels, choose a size, and print them at 100% scale on paper or on a sticker sheet. The dashed lines show where to cut.
3. Scan a label on the app's **Scan** page, or with your phone's own camera app. The app lists the parts in that place.
4. To recount, enter how many pieces there are, and choose **Save count**. Parts that you leave empty keep their stock.

Open the app at the address that you use on your phone when you print the labels, because the QR code contains it. Labels with another address, such as `localhost`, still work on the **Scan** page.

The QR code also contains the name of the location. If you rename a location, print a new label.

### Track what your builds cost

The app keeps one average cost per piece for each part. When you add pieces and say what they cost, it averages their price with the cost of those in stock. An assembly run keeps the cost that each part had when you placed it, so later prices don't change what a build cost.

You can enter a price:

- when you scan a bag. The app suggests TME's price of today for that many pieces, if you saved a TME key. Change it if you paid something else.
- when you import parts from TME.
- on the page of a part, under **Add bought pieces**. This also adds the pieces to your stock.
- on the parts list, under **Prices**, for all parts that you already have. It can fill the empty ones with TME's prices of today. Check them, then save.
- on the page of a part, as **Average cost per piece**, to correct it.

Without a price, the cost is an estimate, and the app says **about**. It uses the average cost, or else the price of the part's first vendor. For parts imported from TME, that is the price for the smallest amount, which is usually higher than what you paid. Builds from before you had this feature are estimated in the same way.

The **Assembly** page lists what the parts of each run cost, in total and per board. While a run is open, this is the **expected** cost: what you placed so far, plus today's cost of what is still to place. Boards that were set aside count towards that, because their parts are used up. Pieces that you lost don't count.

The app doesn't convert currencies. While you have pieces in stock, enter new prices for that part in the same currency.
All prices are either with VAT (gross) or without it (net). Choose which under **Settings**. The app starts with prices with VAT. It converts what it gets from TME and from invoices, so enter your own prices in the same way. If you switch later, prices that you already have don't change. Choose **Update TME prices of all parts** in **Settings** to fetch those again, and check what you paid under **Prices**.

### Import parts from TME

You need your own free TME API key. [TME explains how to get one](https://developers.tme.eu/en/how-to-start). It consists of a token and an application secret.

1. Open **Settings** in the app, and save the token and the application secret.
2. On the parts list, choose **Import from TME** and paste your part numbers, one per line. Add a space and a quantity if you know how many you have:

   ```
   CL10A105KA8NNNC 100
   NE555P 12
   ```

3. Check what was found, set the quantities and locations, and import. Parts that are already in your inventory are left out.

### Import TME invoices

Add what you ordered to the stock, with the prices you paid.

1. On TME's website, set the language to English. Open the list of invoices in your account, and download it as a CSV file. It can hold several invoices.
2. On the parts list, choose **Import invoices** and select the file. Delivery costs are added to your [spending](#see-what-you-spend), not to the stock.
3. Untick what you don't want to add, and change the number of pieces if you already used some. Items that you imported before don't show up again.
4. The file's prices include VAT. If you chose prices without VAT in **Settings**, the app takes it off with your rate.

Some items start unticked, because their pieces may be in your stock already: you scanned a bag from the same order, or the invoice is older than the part in your inventory. If you scan a bag after you imported its invoice, the app warns you.

New parts get their details from TME, if you saved a TME key in **Settings**. Without a key, they get what the file says.

### Cut pieces from strips and tubing

Some parts are bought whole and used in pieces, such as a strip of 40 pins, or a metre of tubing. On the page of the part, choose **Itemize this part**, and enter what one bought piece gives, such as 40 pins or 100 cm. The app converts the stock and its cost, and asks how much each piece needs in the projects that use the part.

- **You buy whole ones.** Invoices, scanned bags, vendor prices and the order list count strips. One strip adds 40 pins to the stock.
- **You use pieces.** In a project, the row says how many pieces a board needs, and how much each one takes, such as 1 × 6 pins.
- **Rests that are too short are thrown away.** Pieces can't be joined, so a strip of 40 pins gives 6 pieces of 6 pins, and 4 pins are left. They stay in stock until you start the next strip, because another project may need a short piece. Each piece costs its share of the whole strip, with the waste.

Parts can only replace each other if they are itemized the same way. When an assembly run uses the part, you can't change how much one bought piece gives any more.

### See what you spend

The **Spending** page lists all money you spent, by month and year. What you paid for parts is there by itself: from invoices with the date of the invoice, and otherwise with the day on which you added the pieces. Parts without a price that you entered aren't there, because the app doesn't know what you paid.

Add everything else on that page, such as a tool, a roll of tubing or postage. You can also correct the date of any purchase, or remove what you didn't buy. That doesn't change your stock. If you delete a part, what you paid for it stays.

Did you import invoices before the app had this page? Open the same file under **Import invoices** again. The app offers to use the dates of the invoices, and to add the delivery costs that were left out.

### Create a project from a KiCad BOM

A project lists the parts that one board needs, and how many of each. In the list of projects, **Different parts** counts each part once, and **Pieces per board** adds up how many go on one board.

1. In KiCad's schematic editor, choose **Tools** > **Generate Bill of Materials**, and export a CSV file.
2. In the app, open **Projects**, choose **New project**, and select the file.
3. Check which column holds what. The app guesses it from the column names. Links to TME product pages work in any column.
4. Choose **Find parts**. The app looks in your inventory first, then at TME if you saved a key.
5. Check the parts and save. Parts that are new are added to your inventory with 0 in stock. Rows without a part are kept, so you can choose one later.

Rows marked "do not populate" are left out. If a row's part number and link are for different products, the app asks you to choose. It also warns when rows with different values have the same part, which usually means that a link was copied and not changed.

If a cell has one link for each reference, such as two links for `D1,D2`, each component gets its own row.

You can also create a project without a file, and add its parts one by one.

### Add fixed costs and a sell price

Some things cost money on every board, but aren't worth keeping in stock, such as cables, tubing or packaging. On the page of a project, choose **Add a fixed cost**, and enter a name and what it costs per board. A fixed cost raises the cost of a board, but isn't a step of the build and isn't on the list of parts to order. The **Assembly** page shows only what the parts cost.

Enter a **Sell price** on the same page to see the profit per board on the dashboard. The app doesn't convert currencies, so it shows no profit if some costs are in another currency than the price.

### See what you can build and what to order

The dashboard is the first page of the app.

- **Can build** says how many boards of a project your stock is enough for, if no other project uses it. Parts that you haven't chosen yet aren't counted.
- **Plan to build** is how many you want to build from now on. The app saves it when you leave the field or press Enter.
- **Missing** lists what the plan still needs. Without a plan, it lists what one board needs.
- **Cost and profit** is what one board costs, and all the boards you plan. Parts count at the average you paid, or else at the vendor's price. The fixed costs of the project come on top. If the project has a sell price, you also see the profit per board. It says **at most** while a part isn't chosen or has no price.
- **Parts to order** adds up what all your plans need, minus your stock. It also estimates the cost of the order, at the vendor's price if there is one.

To order the missing parts, open **Order at TME** above that list. It has the TME symbol and the number of pieces for each part. Copy it, or download it as a CSV file, and load it in [TME's Quick Buy](https://www.tme.eu/en/Profile/QuickBuy/load.html). There you can check it before it goes into your cart. Parts that have no TME symbol are named below it.

A plan doesn't reserve parts or change your stock. To build something, start an assembly run. It lowers the plan, and takes the parts out of stock as you place them.

### Build boards

An assembly run guides you through building a number of boards, and takes the parts out of stock as you place them.

1. In KiCad, create the iBOM page with the [InteractiveHtmlBom](https://github.com/openscopeproject/InteractiveHtmlBom) plugin.
2. In the app, open **Assembly**, choose **New run**, and select the project, the number of boards and the iBOM file. The boards come off the project's plan.
3. Set the phases, such as top side, test, bottom side, test and packaging. Drag them into the order you work in. Then start the run. See below for [what a new run starts with](#choose-the-phases-that-runs-start-with).
4. The board shows where the current part goes. Press Space each time you have placed a part. One step is all pieces of that part on this side of the board.
5. In a test, mark each board as **Works** or **Set aside**. Boards that you set aside get no more parts.
6. Go on with the next phase, now or another day. A board is finished when every phase is done. Every change is saved right away. **Save and close** takes you back to the list of runs, where **Continue** opens the run where you stopped.

The suggested order is fine-pitch chips first, and through-hole parts last, on the bottom side. Drag the steps to change it. On a phone, drag by the dots in front of a step. You can also click any part on the board or in the list to place it next. To build the same board again, choose **Build again** on a run. It keeps the phases, the order and the board, so you only enter the number of boards.

**Undo** takes back what you did since you opened the page. **Lost one** takes a piece out of stock without placing it. If you place more than the stock says, the stock stays at 0 and the app asks you to count the part.

The app matches the iBOM file to the project by reference, such as `C1`. For parts of the project that aren't in the file, such as a cable or a box, you choose the phase. A phase without parts, such as cleaning, is something you mark as done on each board. Parts in the file that aren't in the project are left out.

The dashboard keeps the parts that open runs still need out of what you can build.

### Choose the phases that runs start with

On the page of a project, choose **Set phases for this project** to say which phases its new runs start with. On **New run** you can still change them, for that run only.

A project without its own phases starts with those of its last run. Its first run starts with the phases under **Settings**. **Build again** always keeps the phases of the run that you repeat.

### Keep finished boards in stock

When the last phase of a board is done, the board goes to the **Finished** page by itself, with what it cost at that moment. That is the parts used and the fixed costs of the project, and later price changes don't touch it. If you take back a step of the board, it leaves the stock again.

- **Take out** a board that you gave away, use yourself or broke. It stays in a list below, and **Put back** returns it.
- For runs that you finished before the app kept finished boards, choose **Add to stock** on the Assembly page.
- For boards that you didn't build in the app, use the form at the bottom of the Finished page.

Finished boards stay when you delete their run or project. Boards that you set aside never go to stock.

### Record what you sell

On the **Sales** page, choose the project, how many boards you sold and the price of one. The price starts with the sell price of the project. Under **Commission, shipping**, enter what the whole sale cost you, such as the commission of a marketplace or shipping that you paid. You can also add a note.

The oldest finished boards leave the stock first. The profit is what the buyer paid without the commission, the shipping and what those boards cost to build. If you remove a sale, its boards are in stock again.

### See your balance

The **Balance** page shows three numbers for each month and year, because one alone can mislead:

- **Money** is what buyers paid, without commission, shipping and everything on the Spending page. If you buy parts for 50 boards and sell 5, it is negative until more boards sell.
- **Profit on sales** is what buyers paid, without commission, shipping, the cost of the sold boards and the cost of the lost ones. Boards are lost if you set them aside, gave them away or broke them. It is also shown for each project.
- **On the shelf** is what the parts, unfinished boards and finished boards cost that you have today.

The fixed costs of a project count only in the profit. Enter what you really paid for such things on the Spending page. Commission and shipping that you entered in a sale count by themselves, so don't add them there too. If you delete a run, the boards that were set aside in it no longer count as lost.

### Your TME key

The key is stored unencrypted in the app's database, so your backups contain it too. The app never shows it again after you save it.

[TME's terms](https://developers.tme.eu/en/terms) apply to the data you import.

> [!WARNING]
> The app has no sign-in. With `compose.yaml`, Docker publishes it only to your own computer (`127.0.0.1`). Whoever can reach the app can change your data, so never expose it to the internet.

### Use substitutes

When a part is missing, the dashboard lists parts in stock whose name has the same parameters. Choose **Use as substitute**, and from then on the two count as one: every project uses the stock of both. You can also add and remove substitutes on the page of a part.

Substitutes work both ways. If a part can only replace another in one direction, such as a 25 V capacitor for a 16 V one, choose it in the project instead.

During an assembly run, a step offers the substitutes that are in stock. Choose the one you use, so that the right stock goes down.

## Develop

You also need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and [Node.js 26](https://nodejs.org/).

Start the database, the backend and the frontend, each in its own terminal from the repository root:

```sh
docker compose up db
```

```sh
cd backend
dotnet run --project src/Ppi.Api
```

```sh
cd frontend
npm install
npm run dev
```

Open <http://localhost:5173>. The frontend reloads as you edit and passes `/api` calls to the backend on port 5080. This uses the same database as the Docker app.

### Tests

| What | Where | Command |
| --- | --- | --- |
| Backend, partly against a temporary Postgres container (Docker must be running) | `backend` | `dotnet test` |
| Screens, with a fake API | `frontend` | `npm test` |
| Whole app in a browser, against the running Docker app | `frontend` | `npx playwright install chromium` once, then `npm run test:e2e` |

The browser tests don't call TME. They add parts and projects, and remove them again. The vendors they use, Mouser and TME, stay in the suggestions list.

### Change the database

Edit the entities in `Ppi.Domain` and their table setup in `Ppi.Infrastructure/Configurations`, then create a migration. The app applies it the next time it starts.

```sh
cd backend
dotnet tool restore
dotnet ef migrations add DescribeYourChange --project src/Ppi.Infrastructure --startup-project src/Ppi.Api
```

### Layout

```
backend/src/Ppi.Domain               Entities and their rules
backend/src/Ppi.Application          Use cases: commands with their handlers, and queries
backend/src/Ppi.Infrastructure       Database: EF Core context, table setup, migrations, query handlers
backend/src/Ppi.Api                  Controllers and startup
backend/tests/Ppi.Api.Tests          API, database and convention tests
backend/tests/Ppi.Application.Tests  Tests of the dispatcher
backend/tests/Ppi.Domain.Tests       Tests of the domain rules
frontend/src                         Vue 3 + TypeScript app
frontend/e2e                         Browser test
compose.yaml, Dockerfile             How the app is packaged and run
backup                               The nightly backup, and its test
compose.dokploy.yaml                 The same for a home server with Dokploy
```

Api uses Application and Infrastructure, Infrastructure uses Application, and Application uses Domain.

### Backend conventions

- Commands and queries take the vendor as a parameter. What only one vendor does, such as its API, goes behind `IPartSource`.
- Every class is `sealed`. A test checks this. It leaves out migrations, because `dotnet ef` generates them.
- Entities check their own rules. Create them with their `Create` method, which returns `ErrorOr<T>`, and change them only through their methods.
- Expected failures, such as invalid input, are returned as `ErrorOr` errors, not thrown as exceptions.
- Each use case is a command (`ICommand<TResult>`) or a query (`IQuery<TResult>`) in `Ppi.Application`, with one handler that returns `ErrorOr<TResult>`. Command handlers go in `Ppi.Application`. Query handlers go in `Ppi.Infrastructure`, where they read the database directly.
- Command handlers change data through the repositories in `Ppi.Domain`, and save once at the end with `IUnitOfWork`.
- Scrutor registers the handlers. They must be `public`, or it skips them. A test checks this.
- Controllers send commands and queries through `IDispatcher`, and turn errors into responses with `ToProblem()`. See `PartsController` for an example.
- CSharpier formats the code when you build. On GitHub, the build fails if code isn't formatted.
- Package versions are in `Directory.Packages.props`. Project files name packages without a version.
- Vendor catalogs implement `IPartSource` from `Ppi.Application/Import`. `TmePartSource` is the only one so far.
- Map entities to tables with `IEntityTypeConfiguration` classes, not annotations.

### Frontend conventions

- Every button that does something has an icon from [Lucide](https://lucide.dev/icons/) before its words, such as `<Trash2Icon /> Remove`. Use the same icon for the same action everywhere. Buttons that only pick from a list, such as a board or a phase, have none.

## License

[AGPL-3.0](LICENSE)

The icons are from [Lucide](https://lucide.dev) (ISC license, some of them MIT from Feather). The license texts of all packages in the frontend are in `licenses.txt`, which the build makes and the app serves at `/licenses.txt`. The QR code reader and writer also contain code from zxing-cpp and Zint, whose licenses are in [licenses-qr.txt](frontend/public/licenses-qr.txt).
