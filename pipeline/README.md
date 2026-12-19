# Pipeline — sample data generator

The import code that used to live here (file readers, row validation) is now C#:
`server/src/TradeFlow.Core/Import` — see [server/README.md](../server/README.md).
It runs inside the API, as [ADR-001](../docs/adr/001-in-process-import-pipeline.md) decided.

What is left in this folder is a small stand-alone script:

```
pipeline/
└── sample_data/
    └── generate.py     # writes the files in sample-data/ (20 / 1k / 100k rows)
```

It needs Python 3.11+ and nothing else (standard library only). How to run it:
[sample-data/README.md](../sample-data/README.md#regenerating).

| Concern | Detail |
| --- | --- |
| Owner | Tharushi |
| Backlog | #9 |
