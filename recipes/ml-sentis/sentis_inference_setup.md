---
name: sentis_inference_setup
old_tool: sentis_inference_setup
request_type: sentisInferenceSetup
description: "Which package runs neural networks in Unity, and how the two generations of Sentis differ."
category: ml-sentis
tags: [unity, sentis, inference, onnx, neural-network, note]
params: []
kind: doc
sync: sync
requires: []
qa: clean
---
```text
Unity 2022: package com.unity.sentis 1.x, namespace Unity.Sentis, WorkerFactory.CreateWorker(backend, model).
  The recipe sentis_input_template writes a script for it.
Unity 6:    package com.unity.ai.inference (also called Sentis), namespace Unity.InferenceEngine, new Worker(model, backend).
  The note sentis_inference_run shows the code.
Both import .onnx files as a ModelAsset; the recipe sentis_model_list finds them. Neither runs inside VRChat.
```
