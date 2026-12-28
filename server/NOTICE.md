# NOTICE

UnityMCP-VCC v2 (server/, package/, recipes/, tools/, docs/) is licensed
under the MIT License — see `LICENSE`. Copyright (c) 2026 TunaSync.

Provenance: this project began as a fork of
[swax/UnityMCP-VRC](https://github.com/swax/UnityMCP-VRC) (CC BY-NC 4.0).
The v2 tree is a ground-up rewrite and ships none of the upstream code.
The pre-rewrite fork lineage is preserved only in the development
repository (branch `legacy-v1`, tag `v1-final`) and is not part of this
repository or any published artifact.

## Bundled third-party code (npm package)

The published npm bundle (`build/index.js`) statically includes code from:

- [@modelcontextprotocol/sdk](https://github.com/modelcontextprotocol/typescript-sdk) (MIT)
- [zod](https://github.com/colinhacks/zod) (MIT)
- [zod-to-json-schema](https://github.com/StefanTerdell/zod-to-json-schema) (ISC)
- [ajv](https://github.com/ajv-validator/ajv) and
  [ajv-formats](https://github.com/ajv-validator/ajv-formats) (MIT)
- [fast-deep-equal](https://github.com/epoberezkin/fast-deep-equal) and
  [json-schema-traverse](https://github.com/epoberezkin/json-schema-traverse) (MIT)
- [fast-uri](https://github.com/fastify/fast-uri) (BSD-3-Clause)

Their full licence texts ship next to the bundle in
`build/THIRD_PARTY_LICENSES.txt`, which the build generates from the packages
that actually went into it.
