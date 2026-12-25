# Klacks.Stt

Local speech service for Klacks: speech-to-text and text-to-speech, both through
[sherpa-onnx](https://github.com/k2-fsa/sherpa-onnx), with a Speaches/OpenAI-compatible HTTP API, so Klacks.Api can use
it as a self-hosted provider. CPU only.

- **Speech to text:** NVIDIA Parakeet TDT 0.6B v3 (int8, model id `parakeet-tdt-0.6b-v3-int8`).
  Languages (25): bg cs da de el en es et fi fr hr hu it lt lv mt nl pl pt ro ru sk sl sv uk. Requests for other
  languages are rejected with `unsupported_language`; requests without a language use the model's auto detection.
- **Speech to text, second model:** Ribbon 1 by OpenWhispr (int8, model id `ribbon-1-int8`, AGPL-3.0), a fine-tuned
  Parakeet TDT 0.6B v3 with the same languages. It is used only when a request names it; it writes numbers as words and
  needs about 400 MB more memory than Parakeet.
- **Text to speech:** Supertonic 3 (int8, model id `supertonic-3-int8`, BigScience OpenRAIL-M, ten voices, mono 16-bit
  PCM WAV at the model's 44.1 kHz). Languages (24, probed against the model): bg cs da de el en es et fi fr hr hu it lt
  lv nl pl pt ro ru sk sl sv uk; Maltese (`mt`) is rejected by the model. The language is mandatory.

The models are installed independently; each is loaded on first use and unloaded after `Stt:IdleUnloadSeconds`.

## Endpoints

| Method and path | Description |
|---|---|
| `GET /health` | 200 `{}`; needs no model |
| `GET /version` | 200 `{ "version": "1.3.2" }`: the service version (the `<Version>` of `Klacks.Stt.csproj`, without build metadata). Needs the admin key or a client key once keys are configured; open like every route when none is |
| `GET /v1/models` | `{ "data": [ { "id": "..." } ] }` with every installed model (`parakeet-tdt-0.6b-v3-int8`, `ribbon-1-int8`, `supertonic-3-int8`); an empty list when none is installed |
| `POST /v1/models/{id}` | Downloads the pinned archive of the model, verifies its SHA-256 and extracts it. 201 when installed now, 200 when already present in the current state, 404 `unknown_model`, 502 `download_failed` |
| `POST /v1/audio/transcriptions` | Multipart `file` (WAV: PCM 16-bit or float 32-bit, 8 to 48 kHz, 1 to 8 channels, at most 600 s), optional `language` and `model`: `ribbon-1-int8` selects Ribbon 1, any other name or none means Parakeet; `prompt` is ignored. 200 `{ "text": "..." }`, 400 `unsupported_language` / `invalid_audio`, 413 `payload_too_large` / `audio_too_long`, 429 `busy` (with `Retry-After`), 503 `model_not_installed` |
| `POST /v1/audio/speech` | JSON `{ "input": "...", "voice": "supertonic:F1", "language": "de", "speed": 1.0 }`; `voice` is `supertonic:F1` to `F5` (female) or `supertonic:M1` to `M5` (male), `speed` is optional (0.5 to 2.0, default 1.0). Long text is split at sentence ends into chunks of at most 400 characters and returned as one WAV with 150 ms of silence between chunks. 200 `audio/wav`, 400 `invalid_request` / `unknown_voice` / `unsupported_language`, 413 `text_too_long` (more than 4 000 characters) / `payload_too_large`, 429 `busy` (with `Retry-After`), 500 `synthesis_failed`, 503 `model_not_installed` |

Errors have the shape `{ "error": { "code": "...", "message": "..." } }`. Audio longer than 25 s is split at the
quietest 100 ms window between 20 and 25 s and the segments are joined with a space.

## Security

- **API key (optional).** Set `Stt__ApiKey` (the admin key) or `Stt__ApiKeyFile` (a file holding it) and every endpoint except `GET /health` requires
  `Authorization: Bearer <key>`; anything else gets 401 `unauthorized`. The key is compared in constant time. With no
  key (the default) the service is open and logs a warning at startup, so leave it empty only when nothing but
  trusted callers can reach the port. The caller (Klacks.Api, Klacks.Updater) must send the header once a key is set.
  Client keys (see "Several clients") also close the service; then only the admin key installs models.
- **No browsers.** Any request that carries an `Origin` header is refused with 403 `forbidden_origin`, including
  `/health`. Server-to-server clients never send `Origin`; browsers always do, which blocks CSRF and DNS rebinding.
- **Host filtering.** `AllowedHosts` defaults to `localhost;127.0.0.1;klacks-stt`; other `Host` values get 400. Add the
  name your callers use (for example `host.docker.internal`) through the `AllowedHosts` environment variable.
- **Limits.** Request bodies: 25 MB. Audio: 8 to 48 kHz, 1 to 8 channels, 16-bit PCM or 32-bit float, at most 600 s
  (checked against the bytes actually uploaded, before any buffer is allocated). At most 2 transcriptions run at once
  (`Stt:MaxConcurrentTranscriptions`) and 4 more wait; beyond that the answer is 429 `busy` with `Retry-After: 5`. Speech synthesis has its own gate (2 running,
  `Stt:MaxConcurrentSpeeches`; 4 waiting) so long texts never block recognition; its request bodies are limited to 256 KB. Kestrel allows 32 concurrent connections,
  15 s for request headers and a request body rate of at least 1 KB/s after a 5 s grace period.

## Configuration

Standard ASP.NET Core configuration (`appsettings.json` or environment variables).

| Setting | Env variable | Default | Meaning |
|---|---|---|---|
| `Stt:ModelDirectory` | `Stt__ModelDirectory` | `/models` | Directory that holds the extracted model folder |
| `Stt:NumThreads` | `Stt__NumThreads` | `2` | ONNX threads; match the CPU quota |
| `Stt:IdleUnloadSeconds` | `Stt__IdleUnloadSeconds` | `300` | Unload the model after this many idle seconds |
| `Stt:ApiKey` | `Stt__ApiKey` | empty | Admin key for `Authorization: Bearer`, opens every route; empty disables the check unless client keys are set |
| `Stt:ApiKeyFile` | `Stt__ApiKeyFile` | empty | File holding the admin key instead of `Stt:ApiKey` (see "Admin key from a file"); never together with `Stt:ApiKey` |
| `Stt:ClientKeyFile` | `Stt__ClientKeyFile` | empty | File with one client key hash per line (see "Several clients"); empty: no client keys |
| `Stt:MaxConcurrentTranscriptions` | `Stt__MaxConcurrentTranscriptions` | `2` | Transcriptions that run at once (4 more wait) |
| `Stt:MaxConcurrentSpeeches` | `Stt__MaxConcurrentSpeeches` | `2` | Speech syntheses that run at once (4 more wait) |
| `AllowedHosts` | `AllowedHosts` | `localhost;127.0.0.1;klacks-stt` | Accepted `Host` headers, separated by `;` |
| - | `ASPNETCORE_URLS` / `ASPNETCORE_HTTP_PORTS` | image: `8000` | Listen address |

Parakeet is loaded on the first request and needs about 1.1 GB of RAM for 25 s of audio, Ribbon 1 about 1.5 GB. Only
one of the two is in memory: a request for the other one releases the loaded model first. Supertonic needs about
0.4 GB (measured peak working set of the whole test process, 2 threads, 208 characters of German, 14 s of audio; the
real-time factor was about 0.45 on Windows ARM64). A recognition model and the voice loaded at the
same time: size the process for the sum.

On Linux set `MALLOC_ARENA_MAX=2` (the image does): without it glibc keeps the memory of a released model, and the process
grew to 4.4 GB after eight switches between the two recognition models instead of staying below 2 GB.

## Admin key from a file

`Stt__ApiKeyFile` names a file that holds the admin key, so the key needs to be neither in the environment nor in
`appsettings.json`. It is read once at start and works exactly like `Stt__ApiKey`; change it with a restart.

- The file holds the plain key, UTF-8, at most 4096 bytes. One trailing line break (`\n` or `\r\n`) is removed; any other
  line break, control character or leading/trailing space is refused.
- An empty or blank value means "not set", as for `Stt__ApiKey`.
- Fail closed: if the setting names a file and the file is missing, unreadable, too large, empty, malformed or accessible to
  other users, the service does not start and names the problem (and the path, never the key). Setting `Stt__ApiKey` as
  well is also a start error.
- Linux and macOS: the file must grant nothing to group or others (mode `0600` or `0400`) and be readable by the service
  user. In the image that is `app` (uid 1654): for example `chown 1654 stt-admin-key && chmod 0400 stt-admin-key`. Swarm
  secrets default to `0444` and Kubernetes secret volumes to `0644`; set the mode to `0400` and make uid 1654 the owner. A Compose `file:` secret is a
  bind mount and keeps the owner and mode of the host file.
- Windows: no allow rule (explicit or inherited) may give Everyone, Users, Authenticated Users, Interactive, Network,
  Guests or Anonymous read, write or permission rights on the file; groups are compared by SID. SYSTEM, Administrators and the
  service account are fine. Other accounts and domain groups are not checked: keep the file in a folder that only SYSTEM,
  Administrators and the service account can open.

## Several clients (one key per client)

One service can serve several callers (for example one Distill instance per person on a company server), each with its
own key, so one key can be revoked without touching the others.

- `Stt__ApiKey` stays the **admin key**: it opens every route, including model installation (`POST /v1/models/{id}`).
  A single admin key without a client key file behaves exactly as before.
- `Stt__ClientKeyFile` names a file with one line per client: `<name> <sha256-hex-of-the-key>`. The name is lower case,
  2 to 32 letters or digits, starting with a letter, and unique. Blank lines and lines starting with `#` are skipped.
  The file holds only hashes, never a key. Create a line with:

  ```bash
  key=$(openssl rand -hex 32)
  printf 'anna %s\n' "$(printf '%s' "$key" | sha256sum | cut -d' ' -f1)"
  ```

  Use random keys of at least 128 bits (the hash is not salted) and keep the file readable only by the service.
- A client key may call only `GET /v1/models`, `POST /v1/audio/transcriptions`, `POST /v1/audio/speech` and
  `GET /version`; every other route answers 401. `GET /health` stays open.
- The file is read at start and its content is checked again about once per second; the keys change only when the
  content differs (modification time and size are not used). A client is added, swapped or revoked without a restart,
  and a revocation takes effect within about one second. Replace the file by writing a new one and renaming it over the
  old one. In Docker, bind-mount the **folder** that holds the file read-only, not the file itself: a file bind mount
  keeps the old inode and never sees the renamed file.
- A missing, unreadable or invalid file accepts no client key (fail closed), and so does a hash listed twice. The log
  names the problem and at most the line number, never the content, once per change and already at start. An unreadable
  file is tried again about once per second.
- Slots: `Stt__NumThreads` is the ONNX threads per running task; `Stt__MaxConcurrentTranscriptions` and
  `Stt__MaxConcurrentSpeeches` are the tasks that run at once. Size them so that slots x threads stays within the cores
  of the container (for example 8 cores, 2 threads: up to 4 slots in total). All clients share the same slots.

## Model download

The models are not part of this repository or the image. `POST /v1/models/parakeet-tdt-0.6b-v3-int8` downloads the
pinned archive (about 465 MB) into `Stt:ModelDirectory`, from an unmodified copy of the sherpa-onnx state of 2026-12-14 that is kept in the releases of this repository, because the original archive was replaced several times;
`POST /v1/models/ribbon-1-int8` does the same for Ribbon 1 (about 485 MB, from a fixed revision of its Hugging Face
repository) and `POST /v1/models/supertonic-3-int8` for the voice model (about 123 MB). Each archive is checked against
a pinned SHA-256 before extraction. A Parakeet folder installed before 2026-12-14 (without `bpe.vocab`) stays usable;
the archive was republished then with more accurate int8 files, and the next installation replaces the folder. The Supertonic model is under the BigScience OpenRAIL-M licence with use-based
restrictions: the caller must obtain the user's consent to that licence before it requests the download (Klacks does).

## Run

```
docker run --rm -p 8099:8000 -e Stt__ApiKey=change-me -v klacks-stt-models:/models ghcr.io/heribertg/klacks-stt:<version>
curl -X POST -H "Authorization: Bearer change-me" localhost:8099/v1/models/parakeet-tdt-0.6b-v3-int8
curl -H "Authorization: Bearer change-me" -F file=@sample.wav -F language=de localhost:8099/v1/audio/transcriptions
curl -X POST -H "Authorization: Bearer change-me" localhost:8099/v1/models/supertonic-3-int8
curl -H "Authorization: Bearer change-me" -H "Content-Type: application/json" -d '{"input":"Guten Morgen.","voice":"supertonic:F1","language":"de"}' -o speech.wav localhost:8099/v1/audio/speech
```

Image tags: a stable release `vX.Y.Z` publishes `X.Y.Z` and `latest` (a prerelease only its own version); pushes to
`main` publish `edge` and never move `latest`. Deployments must pin `KLACKS_STT_TAG` to a released version (`X.Y.Z`)
instead of relying on `latest` or `edge`. The `<Version>` in `Klacks.Stt/Klacks.Stt.csproj` is what `GET /version` reports;
it must equal the release tag (`vX.Y.Z` needs `X.Y.Z`), otherwise the tag build fails before any image is pushed. The base images in the Dockerfile are pinned by digest and NuGet
restore is locked (`packages.lock.json`); refresh both deliberately when updating the runtime or a package.

A bind-mounted `/models` directory must be writable by the container user (`app`, uid 1654), for example
`chown 1654 /srv/klacks-stt-models`; named volumes are initialised with the right owner.

From source: `dotnet run --project Klacks.Stt` with `Stt__ModelDirectory` set. Tests: `dotnet test Klacks.Stt.Tests`.
The tests that run the real models are explicit: set `KLACKS_STT_MODEL_DIR` (Parakeet) and
`KLACKS_STT_TTS_MODEL_DIR` (Supertonic) to folders containing the extracted model folder and run
`dotnet test --filter Category=Model`; the Supertonic test is skipped when its folder is absent.

On Windows the same binary runs as the service `KlacksStt` (`UseWindowsService`).

## Licence

Klacks.Stt is AGPL-3.0-only (see `LICENSE`). The speech-to-text model is CC-BY-4.0 by NVIDIA, the optional second one
(Ribbon 1) is AGPL-3.0 by OpenWhispr and built on it, and the voice model (Supertonic 3) is BigScience OpenRAIL-M by
Supertone Inc. Parakeet and Supertonic are converted by k2-fsa and downloaded at install time; see
`NOTICE` for their attributions and `THIRD-PARTY-LICENSES` for the full licence texts of the bundled components
(sherpa-onnx, ONNX Runtime, SharpZipLib, and GPL-3.0 for espeak-ng, which is statically contained in the sherpa-onnx
native library). Both files ship in the Docker image under `/app` and in published output.
