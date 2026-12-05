'use client';

import React, { useState } from 'react';
import {
  Alert,
  Box,
  Button,
  Chip,
  CircularProgress,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  Paper,
  Stack,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TableRow,
  Typography,
} from '@mui/material';
import DownloadIcon from '@mui/icons-material/Download';
import UploadFileIcon from '@mui/icons-material/UploadFile';
import { triggerBlobDownload } from '@/components/portal/formatters';
import { ConfirmDialog } from '@/components/ui/ConfirmDialog';
import { apiClient } from '@/lib/api/client';
import type { StudentImportResultDto } from '@/lib/api/types';

export interface StudentExcelImportDialogProps {
  open: boolean;
  onClose: () => void;
  onImported: (message: string) => void;
  onError: (err: unknown) => void;
}

export function StudentExcelImportDialog({
  open,
  onClose,
  onImported,
  onError,
}: StudentExcelImportDialogProps) {
  const [selectedFile, setSelectedFile] = useState<File | null>(null);
  const [preview, setPreview] = useState<StudentImportResultDto | null>(null);
  const [isBusy, setIsBusy] = useState(false);
  const [confirmOpen, setConfirmOpen] = useState(false);

  const handleClose = () => {
    if (isBusy) return;
    setSelectedFile(null);
    setPreview(null);
    setConfirmOpen(false);
    onClose();
  };

  const handleDownloadTemplate = async () => {
    setIsBusy(true);
    try {
      const blob = await apiClient.getBlob('/api/students/import-template');
      triggerBlobDownload(blob, 'template-importacao-alunos.xlsx');
    } catch (err) {
      onError(err);
    } finally {
      setIsBusy(false);
    }
  };

  const handleFileChange = async (event: React.ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0];
    if (!file) return;

    setSelectedFile(file);
    setPreview(null);
    setIsBusy(true);
    try {
      const formData = new FormData();
      formData.append('file', file);
      const result = await apiClient.post<StudentImportResultDto>(
        '/api/students/import?dryRun=true',
        formData
      );
      setPreview(result);
    } catch (err) {
      onError(err);
    } finally {
      setIsBusy(false);
    }
  };

  const handleConfirmImport = async () => {
    if (!selectedFile) return;
    setIsBusy(true);
    try {
      const formData = new FormData();
      formData.append('file', selectedFile);
      const result = await apiClient.post<StudentImportResultDto>(
        '/api/students/import?dryRun=false',
        formData
      );
      setPreview(result);
      setConfirmOpen(false);
      onImported(`Importação concluída: ${result.importedCount} aluno(s) importado(s).`);
    } catch (err) {
      onError(err);
    } finally {
      setIsBusy(false);
    }
  };

  return (
    <>
      <Dialog open={open} onClose={handleClose} fullWidth maxWidth="md">
        <DialogTitle>Importar alunos via Excel (.xlsx)</DialogTitle>
        <DialogContent>
          <Stack spacing={2.5} sx={{ mt: 1 }}>
            <Alert severity="info">
              Baixe o template oficial com as colunas padronizadas, preencha os dados dos alunos e
              faça upload para visualizar a prévia antes de gravar. Contas criadas receberão troca
              obrigatória de senha no primeiro login.
            </Alert>

            <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2} alignItems="center">
              <Button
                variant="outlined"
                startIcon={<DownloadIcon />}
                onClick={handleDownloadTemplate}
                disabled={isBusy}
              >
                Baixar Template Excel
              </Button>

              <Button
                variant="contained"
                component="label"
                startIcon={<UploadFileIcon />}
                disabled={isBusy}
              >
                Selecionar planilha (.xlsx)
                <input type="file" accept=".xlsx" hidden onChange={handleFileChange} />
              </Button>

              {selectedFile && (
                <Typography variant="body2" color="text.secondary">
                  {selectedFile.name}
                </Typography>
              )}
              {isBusy && <CircularProgress size={20} />}
            </Stack>

            {preview && (
              <Box>
                <Stack direction="row" spacing={1} flexWrap="wrap" useFlexGap sx={{ mb: 2 }}>
                  <Chip label={`Total: ${preview.totalRows}`} />
                  <Chip color="success" label={`Válidos: ${preview.validCount}`} />
                  <Chip color="warning" label={`Duplicados: ${preview.skippedDuplicateCount}`} />
                  <Chip color="error" label={`Erros: ${preview.errorCount}`} />
                  {!preview.dryRun && (
                    <Chip color="primary" label={`Importados: ${preview.importedCount}`} />
                  )}
                </Stack>

                <TableContainer component={Paper} variant="outlined" sx={{ maxHeight: 320 }}>
                  <Table size="small" stickyHeader>
                    <TableHead>
                      <TableRow>
                        <TableCell>Linha</TableCell>
                        <TableCell>Aluno</TableCell>
                        <TableCell>Status</TableCell>
                        <TableCell>Detalhes / Senha temporária</TableCell>
                      </TableRow>
                    </TableHead>
                    <TableBody>
                      {preview.rows.map((row) => (
                        <TableRow key={row.rowNumber}>
                          <TableCell>{row.rowNumber}</TableCell>
                          <TableCell>{row.fullName || '—'}</TableCell>
                          <TableCell>
                            <Chip
                              size="small"
                              color={
                                row.status === 'Imported' || row.status === 'Valid'
                                  ? 'success'
                                  : row.status === 'Duplicate'
                                    ? 'warning'
                                    : 'error'
                              }
                              label={row.status}
                            />
                          </TableCell>
                          <TableCell>
                            {row.temporaryPassword ? (
                              <Typography variant="caption" fontFamily="monospace">
                                Senha temporária: {row.temporaryPassword}
                              </Typography>
                            ) : row.errors.length > 0 ? (
                              row.errors.join(' ')
                            ) : (
                              'Pronto para importar'
                            )}
                          </TableCell>
                        </TableRow>
                      ))}
                    </TableBody>
                  </Table>
                </TableContainer>
              </Box>
            )}
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={handleClose} disabled={isBusy}>
            Fechar
          </Button>
          {preview?.dryRun && preview.validCount > 0 && (
            <Button
              variant="contained"
              onClick={() => setConfirmOpen(true)}
              disabled={isBusy}
            >
              Confirmar importação ({preview.validCount})
            </Button>
          )}
        </DialogActions>
      </Dialog>

      <ConfirmDialog
        open={confirmOpen}
        title="Confirmar importação de alunos?"
        description={`Serão importados ${preview?.validCount ?? 0} aluno(s) válidos. Linhas duplicadas ou com erro serão ignoradas.`}
        confirmLabel="Importar agora"
        isLoading={isBusy}
        onCancel={() => setConfirmOpen(false)}
        onConfirm={handleConfirmImport}
      />
    </>
  );
}
