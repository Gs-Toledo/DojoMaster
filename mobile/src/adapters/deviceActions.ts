import * as Clipboard from 'expo-clipboard';
import * as DocumentPicker from 'expo-document-picker';
import * as FileSystem from 'expo-file-system';
import * as Sharing from 'expo-sharing';
import { isAllowedCertificateMimeType } from '@dojomaster/shared/formatters';

export const MAX_CERTIFICATE_BYTES = 5 * 1024 * 1024;

export interface DownloadAndSharePdfResult {
  shared: boolean;
  uri: string;
}

export interface PickedCertificateFile {
  base64: string;
  contentType: string;
  name: string;
}

function trimHyphens(value: string): string {
  let start = 0;
  let end = value.length;
  while (start < end && value.codePointAt(start) === 45) {
    start += 1;
  }
  while (end > start && value.codePointAt(end - 1) === 45) {
    end -= 1;
  }
  return value.slice(start, end);
}

function sanitizeFileName(fileName: string): string {
  const cleaned = trimHyphens(fileName.trim().replaceAll(/[^a-zA-Z0-9._-]+/g, '-'));
  const base = cleaned || 'document.pdf';
  return base.toLowerCase().endsWith('.pdf') ? base : `${base}.pdf`;
}

export async function copyTextToClipboard(text: string): Promise<void> {
  await Clipboard.setStringAsync(text);
}

export async function downloadAndSharePdf(
  url: string,
  fileName: string,
  accessToken: string | null
): Promise<DownloadAndSharePdfResult> {
  const safeName = sanitizeFileName(fileName);
  const directory = FileSystem.cacheDirectory ?? FileSystem.documentDirectory ?? '';
  const targetUri = `${directory}${safeName}`;

  const headers: Record<string, string> = {
    Accept: 'application/pdf',
  };
  if (accessToken) {
    headers.Authorization = `Bearer ${accessToken}`;
  }

  const downloadResult = await FileSystem.downloadAsync(url, targetUri, { headers });
  if (downloadResult.status >= 400) {
    throw new Error('PDF_DOWNLOAD_FAILED');
  }

  const canShare = await Sharing.isAvailableAsync();
  if (canShare) {
    await Sharing.shareAsync(downloadResult.uri, {
      mimeType: 'application/pdf',
      UTI: 'com.adobe.pdf',
      dialogTitle: safeName,
    });
    return { shared: true, uri: downloadResult.uri };
  }

  return { shared: false, uri: downloadResult.uri };
}

export async function pickCertificateFile(): Promise<PickedCertificateFile | null> {
  const result = await DocumentPicker.getDocumentAsync({
    type: ['application/pdf', 'image/png', 'image/jpeg', 'image/webp'],
    copyToCacheDirectory: true,
    multiple: false,
  });

  if (result.canceled || !result.assets || result.assets.length === 0) {
    return null;
  }

  const asset = result.assets[0];
  const mimeType = (asset.mimeType ?? '').trim().toLowerCase();

  if (!isAllowedCertificateMimeType(mimeType)) {
    throw new Error('INVALID_MIME_TYPE');
  }

  if (typeof asset.size === 'number' && asset.size > MAX_CERTIFICATE_BYTES) {
    throw new Error('FILE_TOO_LARGE');
  }

  const base64 = await FileSystem.readAsStringAsync(asset.uri, {
    encoding: FileSystem.EncodingType.Base64,
  });

  return {
    base64,
    contentType: mimeType,
    name: asset.name,
  };
}
