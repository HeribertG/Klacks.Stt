# Klacks.Stt

Local speech-to-text service for Klacks. It wraps NVIDIA Parakeet TDT 0.6B v3 (int8) through
[sherpa-onnx](https://github.com/k2-fsa/sherpa-onnx) and exposes a Speaches/OpenAI-compatible HTTP API, so
Klacks.Api can use it as a self-hosted STT provider without code changes. CPU only.

Languages (25): bg cs da de el en es et fi fr hr hu it lt lv mt nl pl pt ro ru sk sl sv uk. Requests for other
languages are rejected with `unsupported_language`; requests without a language use the model's auto detection.

## Endpoints

| Method and path | Description |
|---|---|
| `GET /health` | 200 `{}`; needs no model |
| `GET /v1/models` | `{ "data": [ { "id": "parakeet-tdt-0.6b-v3-int8" } ] }` when installed, otherwise an empty list |
| `POST /v1/models/{id}` | Downloads the pinned model archive, verifies its SHA-256 and extracts it. 201 when installed now, 200 when already present, 404 `unknown_model`, 502 `download_failed` |
| `POST /v1/audio/transcriptions` | Multipart `file` (WAV: PCM 16-bit or float 32-bit, any rate or channel count), optional `language`; `model` and `prompt` are ignored. 200 `{ "text": "..." }`, 400 `unsupported_language` / `invalid_audio`, 503 `model_not_installed` |

Errors have the shape `{ "error": { "code": "...", "message": "..." } }`. Audio longer than 25 s is split at the
quietest 100 ms window between 20 and 25 s and the segments are joined with a space. Request bodies are limited to
25 MB.

## Configuration

Standard ASP.NET Core configuration (`appsettings.json` or environment variables).

| Setting | Env variable | Default | Meaning |
|---|---|---|---|
| `Stt:ModelDirectory` | `Stt__ModelDirectory` | `/models` | Directory that holds the extracted model folder |
| `Stt:NumThreads` | `Stt__NumThreads` | `2` | ONNX threads; match the CPU quota |
| `Stt:IdleUnloadSeconds` | `Stt__IdleUnloadSeconds` | `300` | Unload the model after this many idle seconds |
| - | `ASPNETCORE_URLS` / `ASPNETCORE_HTTP_PORTS` | image: `8000` | Listen address |

The model is loaded on the first request and needs about 1.1 GB of RAM for 25 s of audio; give the process 2 GB.

## Model download

The model is not part of this repository or the image. `POST /v1/models/parakeet-tdt-0.6b-v3-int8` downloads the
pinned archive from the sherpa-onnx releases (about 465 MB) into `Stt:ModelDirectory`. The archive is checked against
a pinned SHA-256 before extraction.

## Run

```
docker run --rm -p 8099:8000 -v klacks-stt-models:/models ghcr.io/heribertg/klacks-stt:latest
curl -X POST localhost:8099/v1/models/parakeet-tdt-0.6b-v3-int8
curl -F file=@sample.wav -F language=de localhost:8099/v1/audio/transcriptions
```

A bind-mounted `/models` directory must be writable by the container user (`app`, uid 1654), for example
`chown 1654 /srv/klacks-stt-models`; named volumes are initialised with the right owner.

From source: `dotnet run --project Klacks.Stt` with `Stt__ModelDirectory` set. Tests: `dotnet test Klacks.Stt.Tests`.
The test that runs the real model is explicit: set `KLACKS_STT_MODEL_DIR` to a folder containing the extracted
model folder and run `dotnet test --filter Category=Model`.

On Windows the same binary runs as the service `KlacksStt` (`UseWindowsService`).

## Licence

Klacks.Stt is AGPL-3.0-only (see `LICENSE`). The speech model is CC-BY-4.0 by NVIDIA, converted by k2-fsa; see
`NOTICE` for attributions of the model and `THIRD-PARTY-LICENSES` for the full licence texts of the bundled components
(sherpa-onnx, ONNX Runtime, SharpZipLib). Both files ship in the Docker image under `/app` and in published output.
