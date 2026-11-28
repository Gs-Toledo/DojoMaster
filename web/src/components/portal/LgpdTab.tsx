'use client';

import React, { useState } from 'react';
import {
  Alert,
  Button,
  Card,
  CardContent,
  Dialog,
  DialogActions,
  DialogContent,
  DialogContentText,
  DialogTitle,
  Stack,
  Typography,
} from '@mui/material';
import DeleteForeverIcon from '@mui/icons-material/DeleteForever';
import DownloadIcon from '@mui/icons-material/Download';
import { apiClient, ApiClientError } from '@/lib/api/client';
import type { LgpdExportDto, MemberProfileDto } from '@/lib/api/types';
import { useI18n } from '@/lib/i18n';
import {
  normalizeStudentStatus,
  sanitizeFilenameSegment,
  triggerBlobDownload,
} from './formatters';

export interface LgpdTabProps {
  profile: MemberProfileDto;
  onNotify: (message: string, severity?: 'success' | 'error' | 'info' | 'warning') => void;
  onProfileUpdated: () => void | Promise<void>;
}

export function LgpdTab({ profile, onNotify, onProfileUpdated }: LgpdTabProps) {
  const { t, translateApiError } = useI18n();
  const [isExporting, setIsExporting] = useState(false);
  const [isDeleting, setIsDeleting] = useState(false);
  const [confirmOpen, setConfirmOpen] = useState(false);

  const normalizedStatus = normalizeStudentStatus(profile.status);
  const isInactive = normalizedStatus === 'Inactive';
  const isAnonymized = normalizedStatus === 'Anonymized';

  const handleExport = async () => {
    setIsExporting(true);
    try {
      const payload = await apiClient.get<LgpdExportDto>(
        `/api/lgpd/students/${profile.id}/export`
      );
      const blob = new Blob([JSON.stringify(payload, null, 2)], {
        type: 'application/json',
      });
      const filename = `lgpd-${sanitizeFilenameSegment(profile.fullName)}.json`;
      triggerBlobDownload(blob, filename);
      onNotify(t('lgpd.exportSuccess'), 'success');
    } catch (err) {
      const message =
        err instanceof ApiClientError
          ? translateApiError(err.errorCode, err.apiMessage)
          : t('errors.UNKNOWN_ERROR');
      onNotify(message, 'error');
    } finally {
      setIsExporting(false);
    }
  };

  const handleConfirmDelete = async () => {
    setIsDeleting(true);
    try {
      await apiClient.post(`/api/lgpd/students/${profile.id}/delete`);
      setConfirmOpen(false);
      onNotify(t('lgpd.deleteSuccess'), 'success');
      await onProfileUpdated();
    } catch (err) {
      const message =
        err instanceof ApiClientError
          ? translateApiError(err.errorCode, err.apiMessage)
          : t('errors.UNKNOWN_ERROR');
      onNotify(message, 'error');
    } finally {
      setIsDeleting(false);
    }
  };

  return (
    <Stack spacing={3}>
      <Stack spacing={0.5}>
        <Typography variant="h6">{t('lgpd.title')}</Typography>
        <Typography variant="body2" color="text.secondary">
          {t('lgpd.subtitle')}
        </Typography>
      </Stack>

      {isAnonymized && <Alert severity="info">{t('lgpd.anonymizedNotice')}</Alert>}

      <Card variant="outlined">
        <CardContent>
          <Stack spacing={1.5} alignItems="flex-start">
            <Typography variant="subtitle1" fontWeight={700}>
              {t('lgpd.exportTitle')}
            </Typography>
            <Typography variant="body2" color="text.secondary">
              {t('lgpd.exportDescription')}
            </Typography>
            <Button
              variant="outlined"
              startIcon={<DownloadIcon />}
              disabled={isExporting}
              onClick={handleExport}
            >
              {isExporting ? t('lgpd.exportingData') : t('lgpd.exportData')}
            </Button>
          </Stack>
        </CardContent>
      </Card>

      <Card variant="outlined">
        <CardContent>
          <Stack spacing={1.5} alignItems="flex-start">
            <Typography variant="subtitle1" fontWeight={700}>
              {t('lgpd.deleteTitle')}
            </Typography>
            <Typography variant="body2" color="text.secondary">
              {t('lgpd.deleteDescription')}
            </Typography>

            {!isInactive && !isAnonymized && (
              <Alert severity="warning" sx={{ width: '100%' }}>
                {t('lgpd.activeEnrollmentNotice')}
              </Alert>
            )}

            <Button
              variant="contained"
              color="error"
              startIcon={<DeleteForeverIcon />}
              disabled={!isInactive || isDeleting}
              onClick={() => setConfirmOpen(true)}
            >
              {isDeleting ? t('lgpd.deletingData') : t('lgpd.requestDeletion')}
            </Button>
          </Stack>
        </CardContent>
      </Card>

      <Dialog open={confirmOpen} onClose={() => !isDeleting && setConfirmOpen(false)}>
        <DialogTitle>{t('lgpd.confirmDialogTitle')}</DialogTitle>
        <DialogContent>
          <DialogContentText>
            {t('lgpd.confirmDialogBody', { studentName: profile.fullName })}
          </DialogContentText>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setConfirmOpen(false)} disabled={isDeleting}>
            {t('common.cancel')}
          </Button>
          <Button
            color="error"
            variant="contained"
            disabled={isDeleting}
            onClick={handleConfirmDelete}
          >
            {t('lgpd.confirmDeleteButton')}
          </Button>
        </DialogActions>
      </Dialog>
    </Stack>
  );
}
