# Model Artifacts

- `prod-lightgbm-model.zip`: production model artifact path expected by `AI:Mode=Model`.
- `dev-lightgbm-model.zip`: optional small development artifact path.

Development and test environments can avoid checked-in binaries by using:

- `AI:Mode=TinyModel` for an in-process tiny ML.NET model.
- `AI:Mode=Mock` with `AI:MockProbability` for deterministic probability output.
