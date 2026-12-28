---
name: sentis_inference_run
old_tool: sentis_inference_run
request_type: sentisInferenceRun
description: "Code that runs a neural network with Sentis in Unity 6 and reads the result."
category: ai-sentis
tags: [unity, sentis, inference, worker, tensor, note]
params: []
kind: doc
sync: sync
requires: []
qa: clean
---
```text
using Unity.InferenceEngine;   // package com.unity.ai.inference, Unity 6

var model = ModelLoader.Load(modelAsset);                       // ModelAsset, an imported .onnx file
using var worker = new Worker(model, BackendType.GPUCompute);   // or BackendType.CPU
using var input = new Tensor<float>(new TensorShape(1, 1), new[] { 43f });
worker.Schedule(input);
var output = worker.PeekOutput() as Tensor<float>;              // belongs to the worker
float[] values = output.DownloadToArray();                      // waits for the GPU; ReadbackAndCloneAsync does not
For Sentis 1.x in Unity 2022 see the note sentis_inference_setup.
```
