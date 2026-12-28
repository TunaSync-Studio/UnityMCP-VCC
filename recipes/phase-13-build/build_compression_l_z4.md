---
name: build_compression_l_z4
old_tool: build_compression_l_z4
request_type: buildCompressionLZ4
description: "How to build players and asset bundles with LZ4 or LZMA compression."
category: phase-13-build
tags: [build, compression, lz4, lzma, assetbundle, note]
params: []
kind: doc
sync: sync
requires: []
qa: clean
---
```text
Players: BuildOptions.CompressWithLz4 (or CompressWithLz4HC, slower to build and smaller). There is no option for LZMA.
Asset bundles: BuildAssetBundleOptions.ChunkBasedCompression = LZ4; None = LZMA (smallest, must be unpacked as a whole).
VRChat uploads: the SDK chooses the compression itself.
```
