# FileFlow — Hệ thống xử lý tệp bất đồng bộ

## Thông tin dự án

| Mục | Thông tin |
| --- | --- |
| Tên dự án | FileFlow — Hệ thống xử lý tệp bất đồng bộ (Asynchronous File Processing System) |
| Sinh viên thực hiện | Thang Quốc Khải |
| Mã số sinh viên | 245200264 |
| Lớp | CNTT K23A |
| Đề tài | Số 5 — Hệ thống xử lý tệp bất đồng bộ |

## Project information

| Field | Details |
| --- | --- |
| Project name | FileFlow — Asynchronous File Processing System |
| Student | Thang Quốc Khải |
| Student ID | 245200264 |
| Class | CNTT K23A |
| Topic | No. 5 — Asynchronous File Processing System |

This repository implements Topic 05: an asynchronous file processing system. A client uploads a file through the API, creates a processing job, and receives a job ID while a separate worker processes the file from RabbitMQ. SQL Server stores file metadata and job state; local storage keeps the uploaded and processed files.

## Architecture

```text
Client -> FileProcessing.API -> SQL Server
                    |              ^
                    v              |
                 RabbitMQ -> FileProcessing.Worker
                                  |
                                  v
                         Shared file storage
```

| Project | Responsibility |
| --- | --- |
| `FileProcessing.API` | Uploads files, creates and queries jobs, and downloads results. |
| `FileProcessing.Worker` | Consumes RabbitMQ messages and processes files outside the API request. |
| `FileProcessing.Shared` | Contains database models, enums, DTOs, and the queue message contract. |
| `FileProcessing.Infrastructure` | Contains EF Core, SQL Server, RabbitMQ publishing, storage, and processing services. |

The queue message contains only `JobId`. The worker loads the file path and processing type from SQL Server, so file paths are not trusted from queue payloads.

## Technology and prerequisites

- .NET 10 SDK
- SQL Server (the default connection targets the `SQLEXPRESS` instance; configure the connection string for LocalDB or another instance)
- Docker Desktop for RabbitMQ, or a reachable RabbitMQ server
- RabbitMQ.Client 7.1.2 and EF Core 10.0.14

The default SQL connection targets `(local)\SQLEXPRESS` and creates/uses the `AsyncFileProcessingDb` database. Set the same `ConnectionStrings:DefaultConnection` in the API and Worker settings if your SQL Server instance differs.

The API and Worker must use the same RabbitMQ settings and the same `Storage:RootPath`. The checked-in local configuration points storage at `CustomerSupportSystem/storage`, with `uploads` and `results` subdirectories. Set `Storage:RootPath` to a shared mounted directory when running the applications in separate containers or machines.

## Database setup

1. Install/start SQL Server and update both connection strings if needed.
2. From the repository root, apply the included initial migration:

   ```powershell
   dotnet ef database update --project CustomerSupportSystem/src/FileProcessing.Infrastructure --startup-project CustomerSupportSystem/src/FileProcessing.API
   ```

The schema has `Files` and `ProcessingJobs` tables with a one-to-many relationship. Processing type and status are stored as strings. A file row cannot be deleted while jobs reference it. The migration is included in the repository; the API does not automatically update the database on startup.

## Start RabbitMQ

Run a local RabbitMQ server with the management dashboard:

```powershell
docker run -d --name async-file-processing-rabbitmq -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```

The local defaults are `guest` / `guest`, AMQP port `5672`, and dashboard port `15672`. The management UI is at `http://localhost:15672`. For a non-local deployment, use credentials from environment variables or a secret store rather than the development defaults.

The API declares the durable `file-processing` queue and publishes persistent JSON messages with publisher confirms. The Worker creates these durable queues:

- `file-processing`: work queue
- `file-processing.retry`: messages waiting for retry (5 second TTL)
- `file-processing.dead-letter`: messages that exhausted retries or could not be decoded

Infrastructure failures receive up to three delivery attempts. If publishing a retry fails because RabbitMQ is unavailable, the Worker does not acknowledge the original delivery; RabbitMQ can redeliver it after the connection recovers. Adjust `MaxAttempts`, `RetryDelayMilliseconds`, `PrefetchCount`, and queue names in `FileProcessing.Worker/appsettings.json` as needed.

## Run the applications

Run the API and Worker in separate terminals from the repository root:

```powershell
dotnet run --project CustomerSupportSystem/src/FileProcessing.API
```

```powershell
dotnet run --project CustomerSupportSystem/src/FileProcessing.Worker
```

In Development, Swagger is available at `http://localhost:5080/swagger`. The Worker logs its RabbitMQ connection, job results, and retry/dead-letter decisions.

The browser client is served by the API at `http://localhost:5080/`. It provides upload validation (50 MiB maximum), Compress job creation, live status polling, filtered job history, and ZIP downloads. Start the API and Worker as above, open the client in a browser, upload a file, then create its job. The dashboard summary is available from `GET /jobs/summary` and reports counts across all jobs.

## Release build and local deployment

Run these commands from the repository root. Release builds and publishes the API and Worker into separate folders:

```powershell
dotnet restore .\CustomerSupportSystem\CustomerSupportSystem.slnx
dotnet build .\CustomerSupportSystem\CustomerSupportSystem.slnx -c Release --no-restore
dotnet test .\CustomerSupportSystem\CustomerSupportSystem.slnx -c Release --no-build
dotnet publish .\CustomerSupportSystem\src\FileProcessing.API\FileProcessing.API.csproj -c Release -o .\CustomerSupportSystem\publish\api
dotnet publish .\CustomerSupportSystem\src\FileProcessing.Worker\FileProcessing.Worker.csproj -c Release -o .\CustomerSupportSystem\publish\worker
Test-Path .\CustomerSupportSystem\publish\api\FileProcessing.API.dll
Test-Path .\CustomerSupportSystem\publish\worker\FileProcessing.Worker.dll
```

The current solution has no automated test project, so `dotnet test` does not exercise application behavior. Use the manual checks below until automated API/Worker tests are added. Publish is framework-dependent; install the .NET 10 runtime on the deployment machine.

Before starting either application, start SQL Server and RabbitMQ, apply the migration from the repository root, and create a shared storage directory:

```powershell
dotnet ef database update --project .\CustomerSupportSystem\src\FileProcessing.Infrastructure --startup-project .\CustomerSupportSystem\src\FileProcessing.API
New-Item -ItemType Directory -Force C:\AsyncFileStorage\uploads, C:\AsyncFileStorage\results
docker run -d --name async-file-processing-rabbitmq -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```

If `dotnet ef` is not installed, install the EF Core 10 command-line tool first with `dotnet tool install --global dotnet-ef --version 10.0.14`.

If that RabbitMQ container already exists, start it with `docker start async-file-processing-rabbitmq`. Keep the same database, RabbitMQ queue, and absolute `Storage:RootPath` in both processes. The following settings are local demo values; supply deployment credentials through environment variables or a secret store. In the API terminal:

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Production'
$env:ASPNETCORE_URLS = 'http://localhost:5080'
$env:ConnectionStrings__DefaultConnection = 'Server=(local)\SQLEXPRESS;Database=AsyncFileProcessingDb;Trusted_Connection=True;Encrypt=False;TrustServerCertificate=True;'
$env:RabbitMQ__HostName = 'localhost'
$env:RabbitMQ__Port = '5672'
$env:RabbitMQ__UserName = 'guest'
$env:RabbitMQ__Password = 'guest'
$env:RabbitMQ__QueueName = 'file-processing'
$env:Storage__RootPath = 'C:\AsyncFileStorage'
dotnet .\CustomerSupportSystem\publish\api\FileProcessing.API.dll
```

In a second terminal, set the same database, RabbitMQ, and storage variables, then start the Worker:

```powershell
$env:ConnectionStrings__DefaultConnection = 'Server=(local)\SQLEXPRESS;Database=AsyncFileProcessingDb;Trusted_Connection=True;Encrypt=False;TrustServerCertificate=True;'
$env:RabbitMQ__HostName = 'localhost'
$env:RabbitMQ__Port = '5672'
$env:RabbitMQ__UserName = 'guest'
$env:RabbitMQ__Password = 'guest'
$env:RabbitMQ__QueueName = 'file-processing'
$env:Storage__RootPath = 'C:\AsyncFileStorage'
dotnet .\CustomerSupportSystem\publish\worker\FileProcessing.Worker.dll
```

Open `http://localhost:5080/` for the web client. Swagger is enabled only in Development and is not needed for the client. If the applications are deployed on separate machines or containers, mount the same storage volume at the configured absolute path on both hosts.

## Final demo and acceptance checks

Create `test.txt` with this content:

```text
ASYNC FILE PROCESSING SYSTEM
Project: Topic 05
This is a test file for asynchronous processing.
Processing Type: Compress
```

1. Upload `test.txt` from the client or `POST /files` using multipart field `file`; record the returned file ID and confirm an original file appears under `C:\AsyncFileStorage\uploads`.
2. Create a Compress job with `POST /jobs` and body `{"fileId":"<file-id>","processingType":"Compress"}`; record the returned job ID.
3. Observe the `file-processing` queue and Worker logs. Query `GET /jobs/{jobId}` until the status is `Completed`.
4. Download `GET /files/{fileId}/result?jobId={jobId}` and open the ZIP. It must contain `test.txt` with the original content.
5. Exercise validation and failure responses: unknown file ID (`404`), unsupported processing type (`400`), upload over 50 MiB (`413`), download before completion (`409`), and stop RabbitMQ before creating a job (`503`, with the saved job marked `Failed`).
6. For Worker failure handling, upload a file, create its job, then remove its stored source before the Worker consumes the message. The job should become `Failed`; the Worker should remain running. Review the retry and dead-letter queues for infrastructure failures.
7. Delete a completed ZIP and confirm the download endpoint returns `404`. Republish the same JobId after completion from RabbitMQ Management and confirm the Worker acknowledges it without processing the terminal job again.

Capture the client upload, job state transitions, RabbitMQ queue/consumer view, Worker logs, downloaded ZIP contents, and one failure response for the project defense. The system supports Compress only. It has no transactional outbox, so a process failure between saving a job and publishing its message requires operator recovery; the RabbitMQ retry queue handles bounded Worker infrastructure failures.

### Defense notes

- RabbitMQ decouples a fast HTTP response from longer file processing and buffers jobs while the Worker is unavailable.
- The API validates and stores files and job state. A separate Worker consumes job IDs, loads trusted metadata from SQL Server, and stores results.
- SQL Server keeps file metadata and job status; shared storage keeps source and result bytes.
- Durable queue/messages and manual acknowledgment support redelivery. The Worker skips already terminal jobs and bounds infrastructure retries with retry/dead-letter queues.
- A production outbox, authentication/authorization, distributed storage, and automated integration tests are outside this MVP.

## API

| Method | Endpoint | Description |
| --- | --- | --- |
| `POST` | `/files` | Upload `multipart/form-data` using field `file`. Maximum size: 50 MiB. |
| `GET` | `/files/{fileId}` | Read uploaded file metadata. |
| `POST` | `/jobs` | Create a job with JSON such as `{"fileId":"<guid>","processingType":"Compress"}`. Returns `202 Accepted` after RabbitMQ confirms publication. |
| `GET` | `/jobs/{jobId}` | Read job status and processing details. |
| `GET` | `/jobs?status=Pending&page=1&pageSize=20` | List jobs, optionally filtered by `Pending`, `Processing`, `Completed`, or `Failed`. |
| `GET` | `/jobs/summary` | Return total and per-status job counts for the dashboard. |
| `GET` | `/files/{fileId}/result` | Download the latest completed result for a file. |
| `GET` | `/files/{fileId}/result?jobId={jobId}` | Download a specific job's result for that file. |

The MVP supports the `Compress` processing type. It creates a real ZIP archive and includes the uploaded file under its original filename.

The upload returns `413 Payload Too Large` when the file exceeds 50 MiB. Creating a job for a missing file returns `404`; unsupported processing types return `400`. Result downloads return `409` while the selected job has no completed result and `404` if the file, job, or result file cannot be found.

## Database model

`Files` stores the original and GUID-based stored names, relative storage path, content type, byte size, and upload time. `ProcessingJobs` stores the parent file ID, processing type, status, timestamps, result path, and any failure message. A file can have multiple processing jobs.

The normal job state flow is `Pending` → `Processing` → `Completed` or `Failed`. Duplicate queue deliveries for a completed or failed job are acknowledged without processing it again.

## End-to-end demo checklist

1. Start SQL Server, RabbitMQ, the API, and the Worker.
2. Open the web client at `http://localhost:5080/`, upload `test.txt`, and create a Compress job.
3. Let the client poll `GET /jobs/{jobId}` until the status is `Completed`.
4. Download the ZIP from the client and confirm that it contains the uploaded file. The archive is also stored under `CustomerSupportSystem/storage/results/{jobId}/`.
5. Alternatively, use Swagger to upload `test.txt` using `POST /files`, create a job with `POST /jobs`, and download through `GET /files/{fileId}/result?jobId={jobId}`.
6. For evidence in a project report, capture API responses, the completed job record, the RabbitMQ queues, and the downloaded ZIP contents after running the demo locally.

For an upload failure case, try a file larger than 50 MiB. For job validation, try an unknown file ID or unsupported processing type. To inspect a job that did not finish, use `GET /jobs/{jobId}` and review its `errorMessage`.

## Reliability scope

Jobs are saved before publishing. If RabbitMQ publication fails, the API marks the job `Failed` and returns `503 Service Unavailable`; it does not report an unqueued job as accepted. An outbox is not implemented, so there is no automatic recovery if the process stops between the database save and publishing. The retry queue and dead-letter queue cover bounded Worker-side infrastructure failures.

## Troubleshooting

- `503` from `POST /jobs`: check that RabbitMQ is running and API/Worker queue settings match.
- Database connection errors: start SQL Server and verify both connection strings.
- A job stays `Pending`: confirm the Worker is running against the same SQL Server, RabbitMQ host, and queue.
- A job stays `Processing` after repeated database failures: inspect the dead-letter queue and Worker logs.
- `409` from the result endpoint: inspect the job status and error through `GET /jobs/{jobId}`.
- Missing result file: verify both applications use the same storage root and that the file exists under `storage/results`.
