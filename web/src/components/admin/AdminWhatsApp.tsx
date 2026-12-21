'use client';

import React, { useEffect, useState } from 'react';
import {
  Alert,
  Box,
  Button,
  Chip,
  CircularProgress,
  Divider,
  FormControlLabel,
  Grid,
  Paper,
  Snackbar,
  Stack,
  Switch,
  Tab,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TableRow,
  Tabs,
  TextField,
  Typography,
} from '@mui/material';
import SaveIcon from '@mui/icons-material/Save';
import WhatsAppIcon from '@mui/icons-material/WhatsApp';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { ConfirmDialog } from '@/components/ui/ConfirmDialog';
import { formatPtBrDate } from '@/components/portal/formatters';
import { apiClient, ApiClientError } from '@/lib/api/client';
import type {
  BillingNotificationRuleDto,
  NotificationLogDto,
  UpsertNotificationRuleItem,
} from '@/lib/api/types';
import { useI18n } from '@/lib/i18n';
import { queryKeys } from '@/lib/query/queryKeys';

const TEMPLATE_VARIABLES = [
  { key: '{{nome_aluno}}', label: 'Nome do aluno', sample: 'Lucas Oliveira' },
  { key: '{{valor}}', label: 'Valor da fatura', sample: 'R$ 180,00' },
  { key: '{{vencimento}}', label: 'Data de vencimento', sample: '10/12/2026' },
  { key: '{{link_boleto}}', label: 'Link do boleto', sample: 'https://pay.dojomaster.app/boleto/9876' },
  { key: '{{pix_copia_cola}}', label: 'Pix Copia e Cola', sample: '00020126580014br.gov.bcb.pix...' },
] as const;

const DEFAULT_TEMPLATES: Record<string, string> = {
  BeforeDue:
    'Olá {{nome_aluno}}! Lembramos que sua mensalidade de {{valor}} vence em {{vencimento}}. Pague via Pix: {{pix_copia_cola}}',
  OnDueDate:
    'Olá {{nome_aluno}}! Sua mensalidade de {{valor}} vence hoje ({{vencimento}}). Link do boleto: {{link_boleto}}',
  AfterDue:
    'Olá {{nome_aluno}}, identificamos uma fatura em aberto de {{valor}} com vencimento em {{vencimento}}. Regularize pelo Pix: {{pix_copia_cola}}',
};

const RULE_BADGES: Record<string, { badge: string; helper: string }> = {
  BeforeDue: {
    badge: 'D-3 (Antes do vencimento)',
    helper: 'Lembrete amigável enviado antes da data de vencimento.',
  },
  OnDueDate: {
    badge: 'D0 (No vencimento)',
    helper: 'Aviso enviado no próprio dia do vencimento da fatura.',
  },
  AfterDue: {
    badge: 'D+3 (Após vencimento)',
    helper: 'Cobrança de atraso enviada após o vencimento sem pagamento.',
  },
};

const DEFAULT_RULES: UpsertNotificationRuleItem[] = [
  {
    triggerType: 'BeforeDue',
    daysOffset: -3,
    templateName: 'cobranca_lembrete',
    isActive: true,
    messageTemplate: DEFAULT_TEMPLATES.BeforeDue,
  },
  {
    triggerType: 'OnDueDate',
    daysOffset: 0,
    templateName: 'cobranca_vencimento',
    isActive: true,
    messageTemplate: DEFAULT_TEMPLATES.OnDueDate,
  },
  {
    triggerType: 'AfterDue',
    daysOffset: 3,
    templateName: 'cobranca_atraso',
    isActive: true,
    messageTemplate: DEFAULT_TEMPLATES.AfterDue,
  },
];

export function renderWhatsAppPreview(template: string): string {
  return TEMPLATE_VARIABLES.reduce(
    (acc, variable) => acc.replaceAll(variable.key, variable.sample),
    template
  );
}

export function AdminWhatsApp() {
  const { t, translateApiError } = useI18n();
  const queryClient = useQueryClient();

  const [rules, setRules] = useState<UpsertNotificationRuleItem[]>(DEFAULT_RULES);
  const [selectedRuleIdx, setSelectedRuleIdx] = useState(0);
  const [confirmSaveOpen, setConfirmSaveOpen] = useState(false);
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
          messageTemplate: r.messageTemplate || DEFAULT_TEMPLATES[r.triggerType] || '',
        }))
      );
    }
  }, [fetchedRules]);

  const activeRule = rules[selectedRuleIdx] ?? rules[0];

  const updateActiveRule = (patch: Partial<UpsertNotificationRuleItem>) => {
    setRules((prev) =>
      prev.map((item, idx) => (idx === selectedRuleIdx ? { ...item, ...patch } : item))
    );
  };

  const handleInsertVariable = (placeholder: string) => {
    const current = activeRule?.messageTemplate ?? '';
    const separator = current.length > 0 && !current.endsWith(' ') ? ' ' : '';
    updateActiveRule({ messageTemplate: `${current}${separator}${placeholder}` });
  };

  const handleConfirmSaveRules = async () => {
    setIsSaving(true);
    try {
      await apiClient.put('/api/billing/notification-rules', { rules });
      await queryClient.invalidateQueries({ queryKey: queryKeys.notificationRules });
      setConfirmSaveOpen(false);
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

  const activeMeta = RULE_BADGES[activeRule?.triggerType ?? 'BeforeDue'] ?? {
    badge: activeRule?.triggerType ?? '',
    helper: '',
  };

  const previewText = renderWhatsAppPreview(activeRule?.messageTemplate ?? '');

  return (
    <Box sx={{ maxWidth: 1180, mx: 'auto' }}>
      <Typography variant="h4" sx={{ mb: 3 }}>
        {t('admin.whatsapp.title')}
      </Typography>

      <Paper variant="outlined" sx={{ p: 3, mb: 4 }}>
        <Stack
          direction={{ xs: 'column', sm: 'row' }}
          justifyContent="space-between"
          alignItems={{ sm: 'center' }}
          spacing={2}
          sx={{ mb: 2 }}
        >
          <Box>
            <Typography variant="h6">{t('admin.whatsapp.rulesTitle')}</Typography>
            <Typography variant="body2" color="text.secondary">
              Configure as mensagens de cobrança automática e visualize como o aluno receberá no
              WhatsApp.
            </Typography>
          </Box>
          <Button
            variant="contained"
            startIcon={<SaveIcon />}
            disabled={isSaving || loadingRules}
            onClick={() => setConfirmSaveOpen(true)}
          >
            {t('admin.whatsapp.saveRules')}
          </Button>
        </Stack>

        {loadingRules ? (
          <CircularProgress />
        ) : (
          <Box>
            <Tabs
              value={selectedRuleIdx}
              onChange={(_e, idx: number) => setSelectedRuleIdx(idx)}
              variant="scrollable"
              scrollButtons="auto"
              sx={{ borderBottom: 1, borderColor: 'divider', mb: 3 }}
            >
              {rules.map((rule) => {
                const meta = RULE_BADGES[rule.triggerType];
                return (
                  <Tab
                    key={rule.triggerType}
                    label={
                      <Stack direction="row" spacing={1} alignItems="center">
                        <span>{meta?.badge ?? t(`admin.whatsapp.triggers.${rule.triggerType}`)}</span>
                        <Chip
                          size="small"
                          color={rule.isActive ? 'success' : 'default'}
                          label={rule.isActive ? 'Ativa' : 'Inativa'}
                        />
                      </Stack>
                    }
                  />
                );
              })}
            </Tabs>

            {activeRule && (
              <Grid container spacing={3}>
                <Grid size={{ xs: 12, md: 7 }}>
                  <Stack spacing={2.5}>
                    <Alert severity="info" variant="outlined">
                      {activeMeta.helper}
                    </Alert>

                    <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2} alignItems="center">
                      <TextField
                        label={t('admin.whatsapp.daysOffsetLabel')}
                        type="number"
                        size="small"
                        value={activeRule.daysOffset}
                        onChange={(e) => updateActiveRule({ daysOffset: Number(e.target.value) })}
                        sx={{ width: { xs: '100%', sm: 160 } }}
                      />
                      <TextField
                        label="Nome do template na Meta"
                        size="small"
                        value={activeRule.templateName}
                        onChange={(e) => updateActiveRule({ templateName: e.target.value })}
                        fullWidth
                      />
                      <FormControlLabel
                        control={
                          <Switch
                            checked={activeRule.isActive}
                            onChange={(e) => updateActiveRule({ isActive: e.target.checked })}
                          />
                        }
                        label={t('admin.whatsapp.activeLabel')}
                      />
                    </Stack>

                    <Box>
                      <Typography variant="subtitle2" sx={{ mb: 1 }}>
                        Clique para inserir variáveis na mensagem:
                      </Typography>
                      <Stack direction="row" spacing={1} flexWrap="wrap" useFlexGap>
                        {TEMPLATE_VARIABLES.map((v) => (
                          <Chip
                            key={v.key}
                            label={`${v.label} (${v.key})`}
                            onClick={() => handleInsertVariable(v.key)}
                            variant="outlined"
                            color="primary"
                            size="small"
                            clickable
                          />
                        ))}
                      </Stack>
                    </Box>

                    <TextField
                      label="Texto da mensagem"
                      multiline
                      minRows={4}
                      value={activeRule.messageTemplate ?? ''}
                      onChange={(e) => updateActiveRule({ messageTemplate: e.target.value })}
                      helperText="Use os botões acima para inserir os dados dinâmicos do aluno e da fatura."
                      fullWidth
                    />
                  </Stack>
                </Grid>

                <Grid size={{ xs: 12, md: 5 }}>
                  <Paper
                    variant="outlined"
                    sx={{
                      p: 2.5,
                      height: '100%',
                      bgcolor: (theme) =>
                        theme.palette.mode === 'dark' ? '#0b141a' : '#efeae2',
                      borderRadius: 2,
                    }}
                  >
                    <Stack direction="row" spacing={1} alignItems="center" sx={{ mb: 1.5 }}>
                      <WhatsAppIcon color="success" />
                      <Typography variant="subtitle2" fontWeight={700}>
                        Prévia em tempo real (WhatsApp)
                      </Typography>
                    </Stack>
                    <Divider sx={{ mb: 2 }} />
                    <Box
                      data-testid="whatsapp-live-preview"
                      sx={{
                        p: 2,
                        borderRadius: '0px 12px 12px 12px',
                        bgcolor: (theme) =>
                          theme.palette.mode === 'dark' ? '#005c4b' : '#ffffff',
                        boxShadow: 1,
                        whiteSpace: 'pre-wrap',
                        wordBreak: 'break-word',
                      }}
                    >
                      <Typography variant="body2">
                        {previewText || 'Digite a mensagem ao lado para visualizar a prévia.'}
                      </Typography>
                      <Typography
                        variant="caption"
                        color="text.secondary"
                        sx={{ display: 'block', textAlign: 'right', mt: 1 }}
                      >
                        09:00 ✓✓
                      </Typography>
                    </Box>
                  </Paper>
                </Grid>
              </Grid>
            )}
          </Box>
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

      <ConfirmDialog
        open={confirmSaveOpen}
        title="Salvar regras do Bot WhatsApp?"
        description="As alterações de gatilhos, status ativo e texto das mensagens serão aplicadas imediatamente aos próximos disparos automáticos."
        confirmLabel="Salvar regras"
        isLoading={isSaving}
        onCancel={() => setConfirmSaveOpen(false)}
        onConfirm={handleConfirmSaveRules}
      />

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
