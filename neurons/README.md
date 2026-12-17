# neurons: a small transformer in plain C#

Three files, no libraries, used by [`../humanlike/`](../humanlike/) unchanged (it compiles them in; this folder has no
project of its own). The code comments are in Polish.

| File | What it is |
|---|---|
| `Tensor.cs` | A matrix with autograd: every operation knows its derivative, and `Backward()` chains them. |
| `Transformer.cs` | A transformer block (self-attention + MLP), a small GPT and the Adam optimiser. |
| `TransformerDemo.cs` | The task (reverse a sequence), training, generation and an attention-map printout. |
