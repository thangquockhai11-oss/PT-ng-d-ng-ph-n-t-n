const PAGE_SIZE = 10;
const MAX_UPLOAD_BYTES = 50 * 1024 * 1024;
const TERMINAL_STATUSES = new Set(["Completed", "Failed"]);

const elements = {
  fileInput: document.querySelector("#file-input"),
  dropZone: document.querySelector("#drop-zone"),
  browseButton: document.querySelector("#browse-button"),
  removeFileButton: document.querySelector("#remove-file"),
  filePreview: document.querySelector("#file-preview"),
  fileName: document.querySelector("#file-name"),
  fileSize: document.querySelector("#file-size"),
  uploadButton: document.querySelector("#upload-button"),
  uploadProgress: document.querySelector("#upload-progress"),
  uploadProgressLabel: document.querySelector("#upload-progress-label"),
  uploadMessage: document.querySelector("#upload-message"),
  createButton: document.querySelector("#create-job-button"),
  createHint: document.querySelector("#create-hint"),
  createdJob: document.querySelector("#created-job"),
  createdJobId: document.querySelector("#created-job-id"),
  createdJobStatus: document.querySelector("#created-job-status"),
  createdJobMessage: document.querySelector("#created-job-message"),
  createdJobError: document.querySelector("#created-job-error"),
  createdDownloadButton: document.querySelector("#created-download-button"),
  statusFilter: document.querySelector("#status-filter"),
  refreshButton: document.querySelector("#refresh-button"),
  tableBody: document.querySelector("#jobs-table-body"),
  pageLabel: document.querySelector("#page-label"),
  previousPage: document.querySelector("#previous-page"),
  nextPage: document.querySelector("#next-page"),
  toastRegion: document.querySelector("#toast-region"),
  connectionIndicator: document.querySelector(".connection-indicator")
};

let selectedFile = null;
let uploadedFile = null;
let currentJob = null;
let jobCreatedForUploadedFile = false;
let currentPage = 1;
let visibleJobs = [];
const activePolls = new Set();

async function requestJson(url, options) {
  const response = await fetch(url, options);
  const contentType = response.headers.get("content-type") || "";
  const payload = contentType.includes("application/json") ? await response.json() : null;

  if (!response.ok) {
    const error = new Error(payload?.detail || payload?.title || `Yêu cầu thất bại (${response.status}).`);
    error.status = response.status;
    throw error;
  }

  return payload;
}

function setConnectionState(isConnected) {
  const indicator = elements.connectionIndicator;
  indicator.classList.toggle("is-offline", !isConnected);
  indicator.innerHTML = `<span class="api-dot" aria-hidden="true"></span>${isConnected ? "Kết nối API" : "API chưa kết nối"}`;
}

function showToast(message, kind = "info") {
  const toast = document.createElement("div");
  toast.className = `toast${kind === "error" ? " is-error" : kind === "success" ? " is-success" : ""}`;
  toast.textContent = message;
  elements.toastRegion.append(toast);
  window.setTimeout(() => toast.remove(), 4800);
}

function setInlineMessage(message, kind = "info") {
  elements.uploadMessage.textContent = message;
  elements.uploadMessage.className = `inline-message is-${kind}`;
  elements.uploadMessage.hidden = false;
}

function clearInlineMessage() {
  elements.uploadMessage.hidden = true;
  elements.uploadMessage.textContent = "";
}

function formatBytes(bytes) {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
  return `${(bytes / (1024 * 1024)).toFixed(2)} MiB`;
}

function formatDate(value) {
  if (!value) return "—";
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return "—";
  return new Intl.DateTimeFormat("vi-VN", {
    day: "2-digit", month: "2-digit", year: "numeric", hour: "2-digit", minute: "2-digit"
  }).format(date);
}

function shortId(id) {
  return id ? `${id.slice(0, 8)}…` : "—";
}

function statusLabel(status) {
  return ({
    Pending: "Đang chờ",
    Processing: "Đang xử lý",
    Completed: "Hoàn thành",
    Failed: "Thất bại"
  })[status] || status || "Không rõ";
}

function statusClass(status) {
  return ({
    Pending: "status-pending",
    Processing: "status-processing",
    Completed: "status-completed",
    Failed: "status-failed"
  })[status] || "status-pending";
}

function makeStatusBadge(status) {
  const badge = document.createElement("span");
  badge.className = `status-badge ${statusClass(status)}`;
  badge.textContent = statusLabel(status);
  return badge;
}

function selectFile(file) {
  clearInlineMessage();
  currentJob = null;
  elements.createdJob.hidden = true;
  uploadedFile = null;
  jobCreatedForUploadedFile = false;
  selectedFile = null;
  elements.filePreview.hidden = true;
  elements.dropZone.hidden = false;
  elements.uploadButton.disabled = true;
  elements.createButton.disabled = true;
  elements.createButton.innerHTML = 'Tạo job Compress <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M5 12h14m-6-6 6 6-6 6"/></svg>';

  if (!file) {
    elements.fileInput.value = "";
    elements.uploadButton.innerHTML = '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M12 16V4m0 0L7 9m5-5 5 5M5 15v4a1 1 0 0 0 1 1h12a1 1 0 0 0 1-1v-4"/></svg>Tải tệp lên';
    elements.createHint.textContent = "Tải tệp lên để tiếp tục.";
    return;
  }

  if (file.size === 0) {
    selectedFile = null;
    elements.fileInput.value = "";
    setInlineMessage("Tệp đang trống. Hãy chọn tệp có nội dung.", "error");
    return;
  }
  if (file.size > MAX_UPLOAD_BYTES) {
    selectedFile = null;
    elements.fileInput.value = "";
    setInlineMessage("Kích thước tệp vượt quá giới hạn 50 MiB.", "error");
    return;
  }

  selectedFile = file;
  elements.fileName.textContent = file.name;
  elements.fileName.title = file.name;
  elements.fileSize.textContent = formatBytes(file.size);
  elements.filePreview.hidden = false;
  elements.dropZone.hidden = true;
  elements.uploadButton.disabled = false;
  elements.uploadButton.innerHTML = '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M12 16V4m0 0L7 9m5-5 5 5M5 15v4a1 1 0 0 0 1 1h12a1 1 0 0 0 1-1v-4"/></svg>Tải tệp lên';
  elements.createButton.disabled = true;
  elements.createHint.textContent = "Cần tải tệp lên trước.";
}

function setUploadBusy(isBusy) {
  elements.fileInput.disabled = isBusy;
  elements.browseButton.disabled = isBusy;
  elements.removeFileButton.disabled = isBusy;
  elements.uploadButton.disabled = isBusy || !selectedFile || Boolean(uploadedFile);
  elements.uploadProgress.hidden = !isBusy;
  if (isBusy) elements.uploadProgressLabel.textContent = "Đang tải tệp lên...";
}

async function uploadSelectedFile() {
  if (!selectedFile || uploadedFile) return;
  clearInlineMessage();
  setUploadBusy(true);

  try {
    const formData = new FormData();
    formData.append("file", selectedFile);
    uploadedFile = await requestJson("/files", { method: "POST", body: formData });
    elements.uploadProgressLabel.textContent = "Tải lên thành công";
    elements.uploadButton.disabled = true;
    elements.uploadButton.innerHTML = '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="m5 12.5 4.4 4.4L19.5 6.8"/></svg>Đã tải lên';
    elements.createHint.textContent = `${uploadedFile.originalFileName} đã sẵn sàng.`;
    elements.createButton.disabled = false;
    setInlineMessage(`Đã tải ${uploadedFile.originalFileName} lên thành công. Tiếp tục tạo job Compress.`, "success");
    setConnectionState(true);
  } catch (error) {
    uploadedFile = null;
    elements.uploadButton.disabled = false;
    setInlineMessage(error.message || "Không thể tải tệp lên. Vui lòng thử lại.", "error");
    setConnectionState(error.status !== undefined);
  } finally {
    setUploadBusy(false);
    if (uploadedFile) elements.uploadProgress.hidden = true;
  }
}

async function createJob() {
  if (!uploadedFile || jobCreatedForUploadedFile) return;
  clearInlineMessage();
  elements.createButton.disabled = true;
  elements.createButton.innerHTML = '<span class="progress-spinner" aria-hidden="true"></span>Đang tạo job...';

  try {
    const job = await requestJson("/jobs", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ fileId: uploadedFile.id, processingType: "Compress" })
    });
    currentJob = job;
    jobCreatedForUploadedFile = true;
    elements.createHint.textContent = `Job ${shortId(job.id)} đang được theo dõi.`;
    elements.createButton.disabled = true;
    elements.createButton.innerHTML = 'Job đã được tạo <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m5 12.5 4.4 4.4L19.5 6.8"/></svg>';
    renderCreatedJob(job);
    setInlineMessage(`Đã tạo job ${job.id}. Trạng thái sẽ tự cập nhật.`, "success");
    setConnectionState(true);
    await Promise.all([loadSummary(), loadJobs()]);
    monitorJob(job.id);
  } catch (error) {
    elements.createButton.disabled = !uploadedFile;
    elements.createButton.innerHTML = 'Tạo job Compress <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M5 12h14m-6-6 6 6-6 6"/></svg>';
    setInlineMessage(error.message || "Không thể tạo job. Vui lòng thử lại.", "error");
    setConnectionState(error.status !== undefined);
  }
}

async function loadSummary() {
  try {
    const summary = await requestJson("/jobs/summary");
    for (const key of ["total", "pending", "processing", "completed", "failed"]) {
      const value = document.querySelector(`[data-stat="${key}"]`);
      if (value) value.textContent = Number(summary?.[key] || 0).toLocaleString("vi-VN");
    }
    setConnectionState(true);
  } catch (error) {
    setConnectionState(error.status !== undefined);
    showToast(`Không thể tải thống kê: ${error.message}`, "error");
  }
}

async function loadJobs() {
  elements.refreshButton.classList.add("is-loading");
  const params = new URLSearchParams({ page: String(currentPage), pageSize: String(PAGE_SIZE) });
  if (elements.statusFilter.value) params.set("status", elements.statusFilter.value);

  try {
    const jobs = await requestJson(`/jobs?${params.toString()}`);
    visibleJobs = Array.isArray(jobs) ? jobs : [];
    renderJobs();
    setConnectionState(true);
    for (const job of visibleJobs) {
      if (job.status === "Pending" || job.status === "Processing") monitorJob(job.id);
    }
  } catch (error) {
    elements.tableBody.replaceChildren();
    const row = document.createElement("tr");
    const cell = document.createElement("td");
    cell.colSpan = 7;
    cell.className = "table-placeholder is-error";
    cell.textContent = `Không thể tải công việc: ${error.message}`;
    row.append(cell);
    elements.tableBody.append(row);
    setConnectionState(error.status !== undefined);
    showToast(`Không thể tải danh sách: ${error.message}`, "error");
  } finally {
    elements.refreshButton.classList.remove("is-loading");
  }
}

function renderJobs() {
  elements.tableBody.replaceChildren();
  if (visibleJobs.length === 0) {
    const row = document.createElement("tr");
    const cell = document.createElement("td");
    cell.colSpan = 7;
    cell.className = "table-placeholder";
    cell.textContent = currentPage > 1
      ? "Không còn công việc nào ở trang này."
      : "Chưa có công việc nào phù hợp với bộ lọc.";
    row.append(cell);
    elements.tableBody.append(row);
  } else {
    for (const job of visibleJobs) elements.tableBody.append(createJobRow(job));
  }

  const shown = visibleJobs.length;
  elements.pageLabel.textContent = shown
    ? `Trang ${currentPage} · ${shown} công việc${shown === PAGE_SIZE ? " trở lên" : ""}`
    : `Trang ${currentPage} · 0 công việc`;
  elements.previousPage.disabled = currentPage <= 1;
  elements.nextPage.disabled = shown < PAGE_SIZE;
}

function createJobRow(job) {
  const row = document.createElement("tr");
  row.dataset.jobId = job.id;

  const idCell = document.createElement("td");
  idCell.className = "job-id-cell";
  idCell.textContent = shortId(job.id);
  idCell.title = job.id;

  const fileCell = document.createElement("td");
  const fileName = document.createElement("div");
  fileName.className = "file-name-cell";
  const icon = document.createElement("span");
  icon.className = "mini-file-icon";
  icon.textContent = "FILE";
  const name = document.createElement("span");
  name.textContent = job.originalFileName || "Tệp không xác định";
  name.title = job.originalFileName || "";
  fileName.append(icon, name);
  fileCell.append(fileName);

  const typeCell = document.createElement("td");
  typeCell.className = "processing-cell";
  typeCell.textContent = job.processingType || "—";

  const statusCell = document.createElement("td");
  statusCell.append(makeStatusBadge(job.status));

  const createdCell = document.createElement("td");
  createdCell.className = "date-cell";
  createdCell.textContent = formatDate(job.createdAt);

  const completedCell = document.createElement("td");
  completedCell.className = "date-cell";
  completedCell.textContent = formatDate(job.completedAt);

  const actionCell = document.createElement("td");
  if (job.status === "Completed") {
    const download = document.createElement("button");
    download.className = "table-action";
    download.type = "button";
    download.dataset.downloadJob = job.id;
    download.dataset.fileId = job.fileId;
    download.dataset.fileName = job.originalFileName || "result";
    download.innerHTML = '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M12 4v12m0 0 5-5m-5 5-5-5M5 17v3h14v-3"/></svg>Tải ZIP';
    actionCell.append(download);
  } else if (job.status === "Failed" && job.errorMessage) {
    const details = document.createElement("button");
    details.className = "table-action";
    details.type = "button";
    details.dataset.jobError = job.errorMessage;
    details.textContent = "Xem lỗi";
    actionCell.append(details);
  } else {
    actionCell.textContent = "—";
  }

  row.append(idCell, fileCell, typeCell, statusCell, createdCell, completedCell, actionCell);
  return row;
}

function renderCreatedJob(job) {
  const status = job.status || "Pending";
  elements.createdJob.hidden = false;
  elements.createdJob.dataset.status = status;
  elements.createdJobId.textContent = job.id;
  elements.createdJobId.title = job.id;
  elements.createdJobStatus.className = `status-badge ${statusClass(status)}`;
  elements.createdJobStatus.textContent = statusLabel(status);
  elements.createdJobError.hidden = status !== "Failed" || !job.errorMessage;
  elements.createdJobError.textContent = status === "Failed" ? job.errorMessage || "Job xử lý thất bại." : "";
  elements.createdDownloadButton.hidden = status !== "Completed";
  elements.createdDownloadButton.disabled = status !== "Completed";

  if (status === "Completed") {
    elements.createdJobMessage.textContent = "Tệp ZIP đã sẵn sàng để tải xuống.";
  } else if (status === "Failed") {
    elements.createdJobMessage.textContent = "Không thể xử lý tệp. Xem thông tin lỗi bên dưới.";
  } else if (status === "Processing") {
    elements.createdJobMessage.textContent = "Worker đang nén tệp của bạn...";
  } else {
    elements.createdJobMessage.textContent = "Đang chờ worker xử lý công việc của bạn.";
  }
}

function applyJobUpdate(job) {
  const previous = visibleJobs.find(item => item.id === job.id);
  if (previous) {
    const filter = elements.statusFilter.value;
    if (filter && filter !== job.status) {
      visibleJobs = visibleJobs.filter(item => item.id !== job.id);
    } else {
      visibleJobs = visibleJobs.map(item => item.id === job.id ? job : item);
    }
    renderJobs();
  } else if (currentPage === 1 && !elements.statusFilter.value) {
    visibleJobs = [job, ...visibleJobs.filter(item => item.id !== job.id)].slice(0, PAGE_SIZE);
    renderJobs();
  }

  if (currentJob?.id === job.id) {
    currentJob = job;
    renderCreatedJob(job);
    if (TERMINAL_STATUSES.has(job.status)) {
      elements.createHint.textContent = `Job ${shortId(job.id)} đã ${job.status === "Completed" ? "hoàn thành" : "thất bại"}.`;
    }
  }

  return previous?.status !== job.status;
}

function delay(milliseconds) {
  return new Promise(resolve => window.setTimeout(resolve, milliseconds));
}

async function monitorJob(jobId) {
  if (activePolls.has(jobId)) return;
  activePolls.add(jobId);

  try {
    while (true) {
      await delay(2000);
      let job;
      try {
        job = await requestJson(`/jobs/${encodeURIComponent(jobId)}`);
        setConnectionState(true);
      } catch (error) {
        if (error.status === 404) {
          showToast(`Không tìm thấy job ${shortId(jobId)} khi kiểm tra trạng thái.`, "error");
          return;
        }
        showToast(`Tạm thời không kiểm tra được job ${shortId(jobId)}. Đang thử lại.`, "error");
        await delay(3000);
        continue;
      }

      const statusChanged = applyJobUpdate(job);
      if (statusChanged) await loadSummary();
      if (TERMINAL_STATUSES.has(job.status)) {
        if (currentJob?.id === job.id && job.status === "Failed") {
          showToast(`Job thất bại: ${job.errorMessage || "Lỗi không xác định."}`, "error");
        } else if (currentJob?.id === job.id) {
          showToast("Job đã hoàn thành. Tệp ZIP sẵn sàng tải xuống.", "success");
        }
        await loadJobs();
        return;
      }
    }
  } finally {
    activePolls.delete(jobId);
  }
}

function downloadNameFromResponse(response, fallbackName) {
  const disposition = response.headers.get("content-disposition") || "";
  const encoded = disposition.match(/filename\*=UTF-8''([^;]+)/i);
  if (encoded) {
    try { return decodeURIComponent(encoded[1].trim()); } catch { /* use the plain filename below */ }
  }
  const plain = disposition.match(/filename="?([^";]+)"?/i);
  if (plain) return plain[1].trim();
  const basename = fallbackName.replace(/\.[^.]+$/, "");
  return `${basename || "result"}.zip`;
}

async function downloadResult(fileId, jobId, originalFileName, button) {
  if (!fileId || !jobId) return;
  const originalMarkup = button?.innerHTML;
  if (button) {
    button.disabled = true;
    button.textContent = "Đang tải...";
  }

  try {
    const response = await fetch(`/files/${encodeURIComponent(fileId)}/result?jobId=${encodeURIComponent(jobId)}`);
    if (!response.ok) {
      const contentType = response.headers.get("content-type") || "";
      const payload = contentType.includes("application/json") ? await response.json() : null;
      throw new Error(payload?.detail || payload?.title || `Không thể tải kết quả (${response.status}).`);
    }

    const archive = await response.blob();
    const objectUrl = URL.createObjectURL(archive);
    const anchor = document.createElement("a");
    anchor.href = objectUrl;
    anchor.download = downloadNameFromResponse(response, originalFileName || "result");
    document.body.append(anchor);
    anchor.click();
    anchor.remove();
    window.setTimeout(() => URL.revokeObjectURL(objectUrl), 1000);
    showToast("Đã tải tệp ZIP xuống thiết bị.", "success");
    setConnectionState(true);
  } catch (error) {
    showToast(error.message || "Không thể tải tệp kết quả.", "error");
  } finally {
    if (button) {
      button.disabled = false;
      button.innerHTML = originalMarkup;
    }
  }
}

elements.fileInput.addEventListener("change", event => selectFile(event.target.files?.[0] || null));
elements.browseButton.addEventListener("click", () => elements.fileInput.click());
elements.removeFileButton.addEventListener("click", () => selectFile(null));
elements.uploadButton.addEventListener("click", uploadSelectedFile);
elements.createButton.addEventListener("click", createJob);
elements.statusFilter.addEventListener("change", () => {
  currentPage = 1;
  loadJobs();
});
elements.refreshButton.addEventListener("click", () => {
  Promise.all([loadSummary(), loadJobs()]);
});
elements.previousPage.addEventListener("click", () => {
  if (currentPage > 1) {
    currentPage -= 1;
    loadJobs();
  }
});
elements.nextPage.addEventListener("click", () => {
  if (visibleJobs.length === PAGE_SIZE) {
    currentPage += 1;
    loadJobs();
  }
});
elements.tableBody.addEventListener("click", event => {
  const button = event.target.closest("[data-download-job]");
  if (button) {
    downloadResult(button.dataset.fileId, button.dataset.downloadJob, button.dataset.fileName, button);
    return;
  }
  const errorButton = event.target.closest("[data-job-error]");
  if (errorButton) showToast(errorButton.dataset.jobError, "error");
});
elements.createdDownloadButton.addEventListener("click", () => {
  if (currentJob) downloadResult(currentJob.fileId, currentJob.id, currentJob.originalFileName, elements.createdDownloadButton);
});

for (const eventName of ["dragenter", "dragover"]) {
  elements.dropZone.addEventListener(eventName, event => {
    event.preventDefault();
    elements.dropZone.classList.add("is-dragging");
  });
}
for (const eventName of ["dragleave", "drop"]) {
  elements.dropZone.addEventListener(eventName, event => {
    event.preventDefault();
    elements.dropZone.classList.remove("is-dragging");
  });
}
elements.dropZone.addEventListener("drop", event => {
  const file = event.dataTransfer?.files?.[0];
  if (file) selectFile(file);
});
elements.dropZone.addEventListener("click", event => {
  if (event.target.closest("button")) return;
  elements.fileInput.click();
});
elements.dropZone.addEventListener("keydown", event => {
  if (event.key === "Enter" || event.key === " ") {
    event.preventDefault();
    elements.fileInput.click();
  }
});

async function initialize() {
  await Promise.all([loadSummary(), loadJobs()]);
}

initialize();
