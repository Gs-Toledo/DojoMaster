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
  Divider,
  Drawer,
  FormControl,
  IconButton,
  InputLabel,
  MenuItem,
  Select,
  Stack,
  TextField,
  Typography,
} from '@mui/material';
import AddIcon from '@mui/icons-material/Add';
import CloseIcon from '@mui/icons-material/Close';
import DeleteIcon from '@mui/icons-material/Delete';
import EditIcon from '@mui/icons-material/Edit';
import PictureAsPdfIcon from '@mui/icons-material/PictureAsPdf';
import WarningAmberIcon from '@mui/icons-material/WarningAmber';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { StudentAvatar } from '@/components/StudentAvatar';
import { ConfirmDialog } from '@/components/ui/ConfirmDialog';
import {
  formatBrlFromCents,
  formatPtBrDate,
  normalizeMedicalCertStatus,
  normalizeStudentStatus,
  sanitizeFilenameSegment,
  triggerBlobDownload,
} from '@/components/portal/formatters';
import { apiClient, ApiClientError } from '@/lib/api/client';
import type {
  ComorbidityFlagDto,
  CreateComorbidityRequest,
  StudentDetailDto,
  UpdateComorbidityRequest,
} from '@/lib/api/types';
import { useI18n } from '@/lib/i18n';
import { queryKeys } from '@/lib/query/queryKeys';

export interface StudentDetailDrawerProps {
  studentId: string | null;
  onClose: () => void;
  onNotify: (message: string, severity?: 'success' | 'error' | 'info' | 'warning') => void;
  onChanged: () => void | Promise<void>;
}

export function getComorbiditySeverityColor(
  severity: string
): 'info' | 'warning' | 'error' | 'default' {
  switch (severity) {
    case 'Critical':
      return 'error';
    case 'Attention':
      return 'warning';
    case 'Info':
      return 'info';
    default:
      return 'default';
  }
}

export function StudentDetailDrawer({
  studentId,
  onClose,
  onNotify,
  onChanged,
}: StudentDetailDrawerProps) {
  const { t, translateApiError } = useI18n();
  const queryClient = useQueryClient();

  const [isDownloadingPdf, setIsDownloadingPdf] = useState(false);
  const [dialogOpen, setDialogOpen] = useState(false);
  const [editingFlag, setEditingFlag] = useState<ComorbidityFlagDto | null>(null);
  const [flagTitle, setFlagTitle] = useState('');
  const [flagDescription, setFlagDescription] = useState('');
  const [flagSeverity, setFlagSeverity] = useState<'Info' | 'Attention' | 'Critical'>('Attention');
  const [isSaving, setIsSaving] = useState(false);
  const [deletingFlag, setDeletingFlag] = useState<ComorbidityFlagDto | null>(null);
  const [isDeleting, setIsDeleting] = useState(false);

  const { data: student, isLoading } = useQuery<StudentDetailDto>({
    queryKey: queryKeys.studentDetail(studentId ?? ''),
    queryFn: () => apiClient.get<StudentDetailDto>(`/api/students/${studentId}`),
    enabled: Boolean(studentId),
  });

  const openAddDialog = () => {
    setEditingFlag(null);
    setFlagTitle('');
    setFlagDescription('');
    setFlagSeverity('Attention');
    setDialogOpen(true);
  };

  const openEditDialog = (flag: ComorbidityFlagDto) => {
    setEditingFlag(flag);
    setFlagTitle(flag.title);
    setFlagDescription(flag.description ?? '');
    setFlagSeverity(
      flag.severity === 'Info' || flag.severity === 'Attention' || flag.severity === 'Critical'
        ? flag.severity
        : 'Attention'
    );
    setDialogOpen(true);
  };

  const handleSaveFlag = async (event: React.FormEvent) => {
    event.preventDefault();
    if (!studentId || !flagTitle.trim()) {
      return;
    }

    setIsSaving(true);
    try {
      if (editingFlag) {
        const payload: UpdateComorbidityRequest = {
          title: flagTitle.trim(),
          description: flagDescription.trim() || null,
          severity: flagSeverity,
          isActive: true,
        };
        await apiClient.put(
          `/api/students/${studentId}/comorbidities/${editingFlag.id}`,
          payload
        );
      } else {
        const payload: CreateComorbidityRequest = {
          title: flagTitle.trim(),
          description: flagDescription.trim() || null,
          severity: flagSeverity,
        };
        await apiClient.post(`/api/students/${studentId}/comorbidities`, payload);
      }

      setDialogOpen(false);
      onNotify(t('teacher.drawer.comorbiditySaved'), 'success');
      await queryClient.invalidateQueries({ queryKey: queryKeys.studentDetail(studentId) });
      await onChanged();
    } catch (err) {
      const msg =
        err instanceof ApiClientError
          ? translateApiError(err.errorCode, err.apiMessage)
          : t('errors.UNKNOWN_ERROR');
      onNotify(msg, 'error');
    } finally {
      setIsSaving(false);
    }
  };

  const handleConfirmDeleteFlag = async () => {
    if (!studentId || !deletingFlag) return;
    setIsDeleting(true);
    try {
      await apiClient.delete(`/api/students/${studentId}/comorbidities/${deletingFlag.id}`);
      setDeletingFlag(null);
      onNotify(t('teacher.drawer.comorbidityRemoved'), 'success');
      await queryClient.invalidateQueries({ queryKey: queryKeys.studentDetail(studentId) });
      await onChanged();
    } catch (err) {
      const msg =
        err instanceof ApiClientError
          ? translateApiError(err.errorCode, err.apiMessage)
          : t('errors.UNKNOWN_ERROR');
      onNotify(msg, 'error');
    } finally {
      setIsDeleting(false);
    }
  };

  const handleDownloadPdf = async () => {
    if (!student) return;
    setIsDownloadingPdf(true);
    try {
      const blob = await apiClient.getBlob(`/api/students/${student.id}/enrollment-pdf`);
      triggerBlobDownload(blob, `ficha-${sanitizeFilenameSegment(student.fullName)}.pdf`);
    } catch (err) {
      const msg =
        err instanceof ApiClientError
          ? translateApiError(err.errorCode, err.apiMessage)
          : t('errors.UNKNOWN_ERROR');
      onNotify(msg, 'error');
    } finally {
      setIsDownloadingPdf(false);
    }
  };

  const openInvoices =
    student?.financialSummary?.openInvoices ??
    student?.openInvoices ??
    (student?.invoices ?? []).filter(
      (inv) => inv.status === 'Pending' || inv.status === 'Overdue'
    );

  const activeFlags = (student?.comorbidityFlags ?? []).filter((f) => f.isActive);

  return (
    <>
      <Drawer
        anchor="right"
        open={Boolean(studentId)}
        onClose={onClose}
        PaperProps={{ sx: { width: { xs: '100%', sm: 480 }, p: 3 } }}
      >
        <Stack direction="row" justifyContent="space-between" alignItems="center" sx={{ mb: 2 }}>
          <Typography variant="h6">{t('teacher.drawer.title')}</Typography>
          <IconButton onClick={onClose} aria-label={t('common.close')}>
            <CloseIcon />
          </IconButton>
        </Stack>

        {isLoading && (
          <Box sx={{ display: 'flex', justifyContent: 'center', py: 6 }}>
            <CircularProgress />
          </Box>
        )}

        {!isLoading && student && (
          <Stack spacing={2.5}>
            <Stack direction="row" spacing={2} alignItems="center">
              <StudentAvatar
                avatarUrl={student.avatarUrl}
                resolvedAvatarUrl={student.resolvedAvatarUrl}
                name={student.fullName}
                size={56}
              />
              <Box sx={{ minWidth: 0 }}>
                <Typography variant="h6" noWrap>
                  {student.fullName}
                </Typography>
                <Stack direction="row" spacing={1} sx={{ mt: 0.5 }} flexWrap="wrap" useFlexGap>
                  <Chip
                    size="small"
                    label={t(
                      `common.status.${normalizeStudentStatus(student.status).toLowerCase()}`
                    )}
                    color={
                      normalizeStudentStatus(student.status) === 'Active' ? 'success' : 'default'
                    }
                  />
                  <Chip
                    size="small"
                    label={t(
                      `portal.health.medicalCertStatus.${normalizeMedicalCertStatus(student.medicalCertificateStatus)}`
                    )}
                    variant="outlined"
                  />
                </Stack>
              </Box>
            </Stack>

            <Button
              variant="outlined"
              startIcon={<PictureAsPdfIcon />}
              disabled={isDownloadingPdf}
              onClick={handleDownloadPdf}
            >
              {isDownloadingPdf
                ? t('teacher.drawer.downloadingPdf')
                : t('teacher.drawer.downloadPdf')}
            </Button>

            <Divider />

            <Box>
              <Typography variant="subtitle1" fontWeight={700} sx={{ mb: 1 }}>
                {t('teacher.drawer.openInvoicesTitle')}
              </Typography>
              {openInvoices.length === 0 ? (
                <Alert severity="success">{t('teacher.drawer.noOpenInvoices')}</Alert>
              ) : (
                <Stack spacing={1}>
                  {openInvoices.map((inv) => (
                    <Alert
                      key={inv.id}
                      severity={inv.status === 'Overdue' ? 'error' : 'warning'}
                    >
                      {formatBrlFromCents(inv.amountCents)} — {t('portal.financial.dueDateLabel')}:{' '}
                      {formatPtBrDate(inv.dueDate)} (
                      {t(`portal.financial.invoiceStatus.${inv.status}`)})
                    </Alert>
                  ))}
                </Stack>
              )}
            </Box>

            <Divider />

            <Box>
              <Stack
                direction="row"
                justifyContent="space-between"
                alignItems="center"
                sx={{ mb: 1.5 }}
              >
                <Typography variant="subtitle1" fontWeight={700}>
                  {t('teacher.drawer.comorbiditiesTitle')}
                </Typography>
                <Button
                  size="small"
                  variant="contained"
                  startIcon={<AddIcon />}
                  onClick={openAddDialog}
                >
                  {t('teacher.drawer.addComorbidity')}
                </Button>
              </Stack>

              {activeFlags.length === 0 ? (
                <Typography variant="body2" color="text.secondary">
                  {t('teacher.drawer.noComorbidities')}
                </Typography>
              ) : (
                <Stack spacing={1.25}>
                  {activeFlags.map((flag) => {
                    const color = getComorbiditySeverityColor(flag.severity);
                    return (
                      <Alert
                        key={flag.id}
                        severity={color === 'default' ? 'info' : color}
                        icon={<WarningAmberIcon fontSize="inherit" />}
                        action={
                          <Stack direction="row" spacing={0.5}>
                            <IconButton
                              size="small"
                              aria-label={t('common.edit')}
                              onClick={() => openEditDialog(flag)}
                            >
                              <EditIcon fontSize="small" />
                            </IconButton>
                            <IconButton
                              size="small"
                              aria-label={t('common.delete')}
                              onClick={() => setDeletingFlag(flag)}
                            >
                              <DeleteIcon fontSize="small" />
                            </IconButton>
                          </Stack>
                        }
                      >
                        <Stack direction="row" spacing={1} alignItems="center" flexWrap="wrap">
                          <Typography variant="subtitle2" fontWeight={700}>
                            {flag.title}
                          </Typography>
                          <Chip
                            size="small"
                            color={color}
                            label={t(`teacher.drawer.severity.${flag.severity}`)}
                          />
                        </Stack>
                        {flag.description && (
                          <Typography variant="body2">{flag.description}</Typography>
                        )}
                      </Alert>
                    );
                  })}
                </Stack>
              )}
            </Box>
          </Stack>
        )}
      </Drawer>

      <Dialog open={dialogOpen} onClose={() => !isSaving && setDialogOpen(false)} fullWidth maxWidth="xs">
        <form onSubmit={handleSaveFlag}>
          <DialogTitle>
            {editingFlag
              ? t('teacher.drawer.editComorbidity')
              : t('teacher.drawer.addComorbidity')}
          </DialogTitle>
          <DialogContent>
            <Stack spacing={2} sx={{ mt: 1 }}>
              <TextField
                label={t('teacher.drawer.titleLabel')}
                value={flagTitle}
                onChange={(e) => setFlagTitle(e.target.value)}
                required
                fullWidth
              />
              <TextField
                label={t('teacher.drawer.descriptionLabel')}
                value={flagDescription}
                onChange={(e) => setFlagDescription(e.target.value)}
                multiline
                minRows={2}
                fullWidth
              />
              <FormControl fullWidth>
                <InputLabel id="comorbidity-severity-label">
                  {t('teacher.drawer.severityLabel')}
                </InputLabel>
                <Select
                  labelId="comorbidity-severity-label"
                  label={t('teacher.drawer.severityLabel')}
                  value={flagSeverity}
                  onChange={(e) =>
                    setFlagSeverity(e.target.value as 'Info' | 'Attention' | 'Critical')
                  }
                >
                  <MenuItem value="Info">{t('teacher.drawer.severity.Info')}</MenuItem>
                  <MenuItem value="Attention">{t('teacher.drawer.severity.Attention')}</MenuItem>
                  <MenuItem value="Critical">{t('teacher.drawer.severity.Critical')}</MenuItem>
                </Select>
              </FormControl>
            </Stack>
          </DialogContent>
          <DialogActions>
            <Button onClick={() => setDialogOpen(false)} disabled={isSaving}>
              {t('common.cancel')}
            </Button>
            <Button
              type="submit"
              variant="contained"
              disabled={isSaving || !flagTitle.trim()}
              startIcon={isSaving ? <CircularProgress size={16} color="inherit" /> : undefined}
            >
              {t('teacher.drawer.saveComorbidity')}
            </Button>
          </DialogActions>
        </form>
      </Dialog>

      <ConfirmDialog
        open={Boolean(deletingFlag)}
        title="Remover alerta de saúde?"
        description={`Tem certeza que deseja remover o alerta "${deletingFlag?.title ?? ''}" deste aluno?`}
        confirmLabel="Remover"
        confirmColor="error"
        isLoading={isDeleting}
        onCancel={() => setDeletingFlag(null)}
        onConfirm={handleConfirmDeleteFlag}
      />
    </>
  );
}
