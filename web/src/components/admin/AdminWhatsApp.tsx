'use client';

import React, { useEffect, useState } from 'react';
import {
  Alert,
  Box,
  Button,
  Chip,
  CircularProgress,
  FormControlLabel,
  Grid,
  Paper,
  Snackbar,
  Stack,
  Switch,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TableRow,
  TextField,
  Typography,
} from '@mui/material';
import SaveIcon from '@mui/icons-material/Save';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { formatPtBrDate } from '@/components/portal/formatters';
import { apiClient, ApiClientError } from '@/lib/api/client';
import type {
  BillingNotificationRuleDto,
  NotificationLogDto,
  UpsertNotificationRuleItem,
} from '@/lib/api/types';
import { useI18n } from '@/lib/i18n';
import { queryKeys } from '@/lib/query/queryKeys';

const DEFAULT_RULES: UpsertNotificationRuleItem[] = [
  { triggerType: 'BeforeDue', daysOffset: 3, templateName: 'cobranca_lembrete', isActive: true },
  { triggerType: 'OnDueDate', daysOffset: 0, templateName: 'cobranca_vencimento', isActive: true },
  { triggerType: 'AfterDue', daysOffset: 3, templateName: 'cobranca_atraso', isActive: true },
];

export function AdminWhatsApp() {
  const { t, translateApiError } = useI18n();
  const queryClient = useQueryClient();

  const [rules, setRules] = useState<UpsertNotificationRuleItem[]>(DEFAULT_RULES);
  const [isSaving, setIsSaving] = useState(false);
  const [snackbar, setSnackbar] = useState<{
    open: boolean;
    message: string;
    severity: 'success' | 'error';
  }>({ open: false, message: '', severity: 'success' });

  const { data: fetchedRules = [], isLoading: loadingRules } = useQuery<
    BillingNotificationRuleDto[]
  >({
    queryKey: queryKeys.notificationRules,
    queryFn: () => apiClient.get<BillingNotificationRuleDto[]>('/api/billing/notification-rules'),
  });

  const { data: logs = [], isLoading: loadingLogs } = useQuery<NotificationLogDto[]>({
    queryKey: queryKeys.notificationLogs(),
    queryFn: () => apiClient.get<NotificationLogDto[]>('/api/billing/notifications'),
  });

  useEffect(() => {
    if (fetchedRules.length > 0) {
      setRules(
        fetchedRules.map((r) => ({
          triggerType: r.triggerType,
          daysOffset: r.daysOffset,
          templateName: r.templateName,
          isActive: r.isActive,
        }))
      );
    }
  }, [fetchedRules]);

  const handleSaveRules = async (event: React.FormEvent) => {
    event.preventDefault();
    setIsSaving(true);
    try {
      await apiClient.put('/api/billing/notification-rules', { rules });
      await queryClient.invalidateQueries({ queryKey: queryKeys.notificationRules });
      setSnackbar({ open: true, message: t('admin.whatsapp.rulesSaved'), severity: 'success' });
    } catch (err) {
      const msg =
        err instanceof ApiClientError
          ? translateApiError(err.errorCode, err.apiMessage)
          : t('errors.UNKNOWN_ERROR');
      setSnackbar({ open: true, message: msg, severity: 'error' });
    } finally {
      setIsSaving(false);
    }
  };

  return (
    <Box sx={{ maxWidth: 1150, mx: 'auto' }}>
      <Typography variant="h4" sx={{ mb: 3 }}>
        {t('admin.whatsapp.title')}
      </Typography>

      <Paper variant="outlined" sx={{ p: 3, mb: 4 }}>
        <Typography variant="h6" sx={{ mb: 2 }}>
          {t('admin.whatsapp.rulesTitle')}
        </Typography>

        {loadingRules ? (
          <CircularProgress />
        ) : (
          <form onSubmit={handleSaveRules}>
            <Stack spacing={2}>
              {rules.map((rule, idx) => (
                <Grid container spacing={2} alignItems="center" key={rule.triggerType}>
                  <Grid size={{ xs: 12, sm: 3 }}>
                    <Typography variant="body2" fontWeight={600}>
                      {t(`admin.whatsapp.triggers.${rule.triggerType}`)}
                    </Typography>
                  </Grid>
                  <Grid size={{ xs: 6, sm: 2 }}>
                    <TextField
                      label={t('admin.whatsapp.daysOffsetLabel')}
                      type="number"
                      size="small"
                      value={rule.daysOffset}
                      onChange={(e) => {
                        const val = Number(e.target.value);
                        setRules((prev) =>
                          prev.map((item, i) => (i === idx ? { ...item, daysOffset: val } : item))
                        );
                      }}
                      fullWidth
                    />
                  </Grid>
                  <Grid size={{ xs: 6, sm: 5 }}>
                    <TextField
                      label={t('admin.whatsapp.templateNameLabel')}
                      size="small"
                      value={rule.templateName}
                      onChange={(e) => {
                        const val = e.target.value;
                        setRules((prev) =>
                          prev.map((item, i) => (i === idx ? { ...item, templateName: val } : item))
                        );
                      }}
                      fullWidth
                    />
                  </Grid>
                  <Grid size={{ xs: 12, sm: 2 }}>
                    <FormControlLabel
                      control={
                        <Switch
                          checked={rule.isActive}
                          onChange={(e) => {
                            const checked = e.target.checked;
                            setRules((prev) =>
                              prev.map((item, i) =>
                                i === idx ? { ...item, isActive: checked } : item
                              )
                            );
                          }}
                        />
                      }
                      label={t('admin.whatsapp.activeLabel')}
                    />
                  </Grid>
                </Grid>
              ))}

              <Box>
                <Button type="submit" variant="contained" startIcon={<SaveIcon />} disabled={isSaving}>
                  {t('admin.whatsapp.saveRules')}
                </Button>
              </Box>
            </Stack>
          </form>
        )}
      </Paper>

      <Typography variant="h6" sx={{ mb: 1.5 }}>
        {t('admin.whatsapp.logsTitle')}
      </Typography>

      {loadingLogs ? (
        <CircularProgress />
      ) : logs.length === 0 ? (
        <Alert severity="info">{t('admin.whatsapp.noLogs')}</Alert>
      ) : (
        <TableContainer component={Paper} variant="outlined">
          <Table size="small">
            <TableHead>
              <TableRow>
                <TableCell>{t('admin.whatsapp.colSentAt')}</TableCell>
                <TableCell>{t('admin.whatsapp.colPhone')}</TableCell>
                <TableCell>{t('admin.whatsapp.colTrigger')}</TableCell>
                <TableCell>{t('admin.whatsapp.colStatus')}</TableCell>
                <TableCell>{t('admin.whatsapp.colError')}</TableCell>
              </TableRow>
            </TableHead>
            <TableBody>
              {logs.map((log) => (
                <TableRow key={log.id} hover>
                  <TableCell>{formatPtBrDate(log.sentAtUtc)}</TableCell>
                  <TableCell>{log.recipientPhone}</TableCell>
                  <TableCell>{log.triggerType}</TableCell>
                  <TableCell>
                    <Chip
                      size="small"
                      color={
                        log.status === 'Read' || log.status === 'Delivered'
                          ? 'success'
                          : log.status === 'Failed'
                            ? 'error'
                            : 'info'
                      }
                      label={t(`admin.whatsapp.logStatus.${log.status}`)}
                    />
                  </TableCell>
                  <TableCell>{log.errorMessage || '—'}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </TableContainer>
      )}

      <Snackbar
        open={snackbar.open}
        autoHideDuration={4000}
        onClose={() => setSnackbar((prev) => ({ ...prev, open: false }))}
      >
        <Alert severity={snackbar.severity} variant="filled">
          {snackbar.message}
        </Alert>
      </Snackbar>
    </Box>
  );
}
