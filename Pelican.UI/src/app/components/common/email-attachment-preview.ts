const attachmentPreviewTypes: Record<string, string> = {
  png: 'image/png', jpg: 'image/jpeg', jpeg: 'image/jpeg', gif: 'image/gif',
  webp: 'image/webp', bmp: 'image/bmp', avif: 'image/avif', ico: 'image/x-icon', pdf: 'application/pdf',
};

export function createEmailAttachmentPreview(name: string, data: string): {url: string; type: string} {
  const bytes = Uint8Array.from(atob(data), character => character.charCodeAt(0));
  const extension = name.split('.').pop()?.toLowerCase() ?? '';
  let type = Object.hasOwn(attachmentPreviewTypes, extension)
    ? attachmentPreviewTypes[extension]
    : 'application/octet-stream';
  if (type === 'application/pdf' && new TextDecoder().decode(bytes.subarray(0, 5)) !== '%PDF-') {
    type = 'application/octet-stream';
  }
  const url = URL.createObjectURL(new Blob([bytes], {type}));
  return {url, type};
}
