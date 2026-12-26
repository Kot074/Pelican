export function downloadDocument(documentFile: Blob, filename: string): void {
  const url = URL.createObjectURL(documentFile);
  const link = document.createElement('a');
  link.href = url;
  link.download = filename;
  link.click();
  window.setTimeout(() => URL.revokeObjectURL(url), 1000);
}
