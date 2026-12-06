# Frontend — Next.js UI

The screens users click on: trade list, trade form, import page.

| Concern | Detail |
| --- | --- |
| Stack | Next.js, TypeScript, React |
| Owner | Deshani |
| Backlog | #18, #23, #28, #29 |

## Layout

```
frontend/
├── app/                # App Router pages
│   ├── trades/         # list, create, edit, cancel
│   └── imports/        # upload, results, rejected rows
├── components/         # shared UI (TradeTable, TradeForm, RejectTable)
├── lib/                # API client and shared types
├── public/
├── package.json
└── tsconfig.json
```

## Screens

| Screen | Purpose | Issue |
| --- | --- | --- |
| `/trades` | List with search, filters (date, instrument, side, status) and pagination | #18 |
| `/trades/new` | Create a trade with client-side validation | #23 |
| `/trades/[id]/edit` | Amend a trade | #23 |
| `/trades/[id]` | Cancel a trade, with a confirm step | #29 |
| `/imports` | Upload a file, show accepted/rejected counts and each reject reason | #28 |

## Rules

- Client-side validation mirrors the API rules exactly. The API remains the authority.
- Cancel requires an explicit confirmation and only changes status.

**Status: empty skeleton.** Implementation lands with the issues listed above.
