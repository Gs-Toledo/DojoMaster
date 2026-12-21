'use client';

import React, { useEffect, useState } from 'react';
import {
  Alert,
  AlertTitle,
  Box,
  Button,
  Chip,
  CircularProgress,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  Divider,
  FormControl,
  InputLabel,
  MenuItem,
  Paper,
  Select,
  Stack,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TableRow,
  TextField,
  Typography,
} from '@mui/material';
import CheckCircleOutlineIcon from '@mui/icons-material/CheckCircleOutline';
import ContentCopyIcon from '@mui/icons-material/ContentCopy';
import LockIcon from '@mui/icons-material/Lock';
import RefreshIcon from '@mui/icons-material/Refresh';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { formatPtBrDate } from '@/components/portal/formatters';
import { ConfirmDialog } from '@/components/ui/ConfirmDialog';
import { apiClient, ApiClientError } from '@/lib/api/client';
import type {
  AcademyPaymentConfigDto,
  PaymentGatewayEnvironment,
  RotateWebhookTokenResponse,
  TestPaymentConfigResponse,
} from '@/lib/api/types';
import { useI18n } from '@/lib/i18n';
import { queryKeys } from '@/lib/query/queryKeys';

export interface AdminPaymentGatewayTabProps {
  onNotify: (message: string, severity?: 'success' | 'error') => void;
}

const AUDIT_ACTION_LABELS: Record<string, string> = {
  Configured: 'Conta configurada',
  Updated: 'Chave/conta alterada',
  RotatedWebhookToken: 'Token de webhook rotacionado',
  Disabled: 'Desativado',
};

function getGatewayStatusLabel(config?: AcademyPaymentConfigDto): string {
  if (!config?.isConfigured) {
    return 'Não configurado';
  }
  return config.usingGlobalFallback
    ? 'Ativo (Chave global do servidor)'
    : 'Conectado (Chave da academia)';
}

function PaymentConfigAuditSection({
  auditLogs,
}: Readonly<{ auditLogs?: AcademyPaymentConfigDto['auditLogs'] }>) {
  return (
    <Paper variant="outlined" sx={{ p: 3 }}>
      <Typography variant="h6" sx={{ mb: 1.5 }}>
        Histórico de Auditoria do Gateway
      </Typography>
      <Divider sx={{ mb: 2 }} />
      {!auditLogs || auditLogs.length === 0 ? (
        <Alert severity="info">Nenhuma alteração de gateway registrada ainda.</Alert>
      ) : (
        <TableContainer>
          <Table size="small">
            <TableHead>
              <TableRow>
                <TableCell>Data</TableCell>
                <TableCell>Ação</TableCell>
                <TableCell>Anterior</TableCell>
                <TableCell>Novo destino</TableCell>
              </TableRow>
            </TableHead>
            <TableBody>
              {auditLogs.map((log) => (
                <TableRow key={log.id}>
                  <TableCell>{formatPtBrDate(log.createdAtUtc)}</TableCell>
                  <TableCell>{AUDIT_ACTION_LABELS[log.action] ?? log.action}</TableCell>
                  <TableCell>{log.previousAccountSummary || '—'}</TableCell>
                  <TableCell>{log.newAccountSummary || '—'}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </TableContainer>
      )}
    </Paper>
  );
}

export function AdminPaymentGatewayTab({ onNotify }: Readonly<AdminPaymentGatewayTabProps>) {
  const { t, translateApiError } = useI18n();
  const queryClient = useQueryClient();

  const [environment, setEnvironment] = useState<PaymentGatewayEnvironment>('Sandbox');
  const [apiKey, setApiKey] = useState('');
  const [currentPassword, setCurrentPassword] = useState('');
  const [testResult, setTestResult] = useState<TestPaymentConfigResponse | null>(null);
  const [revealedWebhookToken, setRevealedWebhookToken] = useState<string | null>(null);
  const [confirmSaveOpen, setConfirmSaveOpen] = useState(false);
  const [rotateDialogOpen, setRotateDialogOpen] = useState(false);
  const [rotatePassword, setRotatePassword] = useState('');
  const [isBusy, setIsBusy] = useState(false);

  const { data: config, isLoading } = useQuery<AcademyPaymentConfigDto>({
    queryKey: queryKeys.adminPaymentConfig,
    queryFn: () => apiClient.get<AcademyPaymentConfigDto>('/api/academies/me/payment-config'),
  });

  useEffect(() => {
    if (config) {
      setEnvironment(config.environment);
    }
  }, [config]);

  const handleApiError = (err: unknown) => {
    const msg =
      err instanceof ApiClientError
        ? translateApiError(err.errorCode, err.apiMessage)
        : t('errors.UNKNOWN_ERROR');
    onNotify(msg, 'error');
  };

  const handleTestConnection = async () => {
    setIsBusy(true);
    setTestResult(null);
    try {
      const res = await apiClient.post<TestPaymentConfigResponse>(
        '/api/academies/me/payment-config/test',
        {
          environment,
          apiKey: apiKey.trim() || null,
        }
      );
      setTestResult(res);
      if (res.isValid) {
        onNotify('Conexão validada com sucesso no Asaas!');
        await queryClient.invalidateQueries({ queryKey: queryKeys.adminPaymentConfig });
      } else {
        onNotify(res.errorMessage || 'Falha ao validar a chave no Asaas.', 'error');
      }
    } catch (err) {
      handleApiError(err);
    } finally {
      setIsBusy(false);
    }
  };

  const handleConfirmSave = async () => {
    setIsBusy(true);
    try {
      const saved = await apiClient.put<AcademyPaymentConfigDto>(
        '/api/academies/me/payment-config',
        {
          environment,
          apiKey: apiKey.trim(),
          currentPassword,
        }
      );
      setConfirmSaveOpen(false);
      setApiKey('');
      setCurrentPassword('');
      setTestResult(null);
      if (saved.revealedWebhookToken) {
        setRevealedWebhookToken(saved.revealedWebhookToken);
      }
      onNotify('Gateway de pagamento salvo e criptografado com sucesso!');
      await queryClient.invalidateQueries({ queryKey: queryKeys.adminPaymentConfig });
    } catch (err) {
      handleApiError(err);
    } finally {
      setIsBusy(false);
    }
  };

  const handleRotateWebhookToken = async () => {
    if (!rotatePassword.trim()) return;
    setIsBusy(true);
    try {
      const rotated = await apiClient.post<RotateWebhookTokenResponse>(
        '/api/academies/me/payment-config/rotate-webhook-token',
        { currentPassword: rotatePassword }
      );
      setRevealedWebhookToken(rotated.webhookToken);
      setRotateDialogOpen(false);
      setRotatePassword('');
      onNotify('Token de webhook rotacionado! Copie o novo segredo exibido abaixo.');
      await queryClient.invalidateQueries({ queryKey: queryKeys.adminPaymentConfig });
    } catch (err) {
      handleApiError(err);
    } finally {
      setIsBusy(false);
    }
  };

  const handleCopy = async (text: string, label: string) => {
    try {
      await navigator.clipboard.writeText(text);
      onNotify(`${label} copiado para a área de transferência.`);
    } catch {
      onNotify('Não foi possível copiar automaticamente.', 'error');
    }
  };

  if (isLoading) {
    return <CircularProgress />;
  }

  return (
    <Stack spacing={3}>
      <Paper variant="outlined" sx={{ p: 3 }}>
        <Stack
          direction={{ xs: 'column', sm: 'row' }}
          justifyContent="space-between"
          alignItems={{ sm: 'center' }}
          spacing={1}
          sx={{ mb: 2 }}
        >
          <Box>
            <Typography variant="h6">Conta de Recebimento (Asaas)</Typography>
            <Typography variant="body2" color="text.secondary">
              Gerencie com segurança qual conta Asaas recebe os pagamentos de Pix, Boleto e Cartão
              desta academia. Os dados bancários de saque permanecem protegidos dentro do próprio
              Asaas.
            </Typography>
          </Box>
          <Stack direction="row" spacing={1}>
            <Chip
              color={config?.isConfigured ? 'success' : 'warning'}
              icon={config?.isConfigured ? <CheckCircleOutlineIcon /> : undefined}
              label={getGatewayStatusLabel(config)}
            />
            {config?.isConfigured && (
              <Chip
                variant="outlined"
                color={config.environment === 'Production' ? 'primary' : 'default'}
                label={config.environment === 'Production' ? 'Produção' : 'Sandbox'}
              />
            )}
          </Stack>
        </Stack>

        {config?.isConfigured && !config.usingGlobalFallback && (
          <Alert severity="success" variant="outlined" sx={{ mb: 2.5 }}>
            <AlertTitle>Destino atual dos recebimentos</AlertTitle>
            <Typography variant="body2">
              <strong>Titular:</strong> {config.connectedAccountName || 'Conta Asaas conectada'}
              {config.connectedAccountDocument ? ` — ${config.connectedAccountDocument}` : ''}
            </Typography>
            <Typography variant="body2">
              <strong>Chave salva (criptografada):</strong> {config.apiKeyMasked}
              {config.connectedWalletId ? ` • Wallet: ${config.connectedWalletId}` : ''}
            </Typography>
            {config.lastTestedAtUtc && (
              <Typography variant="caption" color="text.secondary">
                Última validação: {formatPtBrDate(config.lastTestedAtUtc)}
              </Typography>
            )}
          </Alert>
        )}

        <Stack spacing={2}>
          <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
            <FormControl size="small" sx={{ minWidth: 200 }}>
              <InputLabel id="gateway-env-label">Ambiente Asaas</InputLabel>
              <Select
                labelId="gateway-env-label"
                label="Ambiente Asaas"
                value={environment}
                onChange={(e) => setEnvironment(e.target.value as PaymentGatewayEnvironment)}
              >
                <MenuItem value="Sandbox">Sandbox (Testes)</MenuItem>
                <MenuItem value="Production">Produção (Real)</MenuItem>
              </Select>
            </FormControl>

            <TextField
              size="small"
              type="password"
              label="Nova Chave de API Asaas ($aact_...)"
              placeholder="Cole a chave gerada em Integrações → Chaves de API no Asaas"
              value={apiKey}
              onChange={(e) => setApiKey(e.target.value)}
              autoComplete="off"
              fullWidth
            />
          </Stack>

          <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2} alignItems={{ sm: 'center' }}>
            <TextField
              size="small"
              type="password"
              label="Sua senha atual de Administrador (obrigatória para salvar)"
              value={currentPassword}
              onChange={(e) => setCurrentPassword(e.target.value)}
              autoComplete="current-password"
              fullWidth
            />

            <Button
              variant="outlined"
              onClick={handleTestConnection}
              disabled={isBusy}
              sx={{ whiteSpace: 'nowrap' }}
            >
              Testar conexão
            </Button>

            <Button
              variant="contained"
              startIcon={<LockIcon />}
              onClick={() => setConfirmSaveOpen(true)}
              disabled={isBusy || !apiKey.trim() || !currentPassword.trim()}
              sx={{ whiteSpace: 'nowrap' }}
            >
              Salvar chave segura
            </Button>
          </Stack>

          {testResult && (
            <Alert severity={testResult.isValid ? 'success' : 'error'}>
              {testResult.isValid ? (
                <>
                  <strong>Conexão confirmada!</strong> Titular:{' '}
                  {testResult.accountName || 'Conta Asaas'}{' '}
                  {testResult.maskedDocument ? `(${testResult.maskedDocument})` : ''}
                </>
              ) : (
                testResult.errorMessage || 'Chave inválida.'
              )}
            </Alert>
          )}
        </Stack>
      </Paper>

      <Paper variant="outlined" sx={{ p: 3 }}>
        <Typography variant="h6" sx={{ mb: 1 }}>
          Webhook & Sincronização de Pagamentos
        </Typography>
        <Typography variant="body2" color="text.secondary" sx={{ mb: 2 }}>
          Quando tiver um domínio HTTPS em produção, cadastre a URL e o token abaixo no painel do
          Asaas para baixa automática. Enquanto estiver sem domínio, use o botão{' '}
          <strong>Sincronizar</strong> na aba de Faturas.
        </Typography>

        <Stack spacing={2}>
          <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1.5} alignItems={{ sm: 'center' }}>
            <TextField
              size="small"
              label="URL de Webhook exclusiva desta academia"
              value={config?.webhookUrl ?? ''}
              slotProps={{ input: { readOnly: true } }}
              fullWidth
            />
            <Button
              variant="outlined"
              startIcon={<ContentCopyIcon />}
              onClick={() => handleCopy(config?.webhookUrl ?? '', 'URL do webhook')}
              sx={{ whiteSpace: 'nowrap' }}
            >
              Copiar URL
            </Button>
          </Stack>

          <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1.5} alignItems={{ sm: 'center' }}>
            <TextField
              size="small"
              label="Token de autenticação (asaas-access-token)"
              value={config?.webhookTokenMasked ?? 'Salve a chave de API para gerar'}
              slotProps={{ input: { readOnly: true } }}
              fullWidth
            />
            <Button
              variant="outlined"
              startIcon={<RefreshIcon />}
              disabled={!config?.isConfigured || config.usingGlobalFallback || isBusy}
              onClick={() => setRotateDialogOpen(true)}
              sx={{ whiteSpace: 'nowrap' }}
            >
              Rotacionar token
            </Button>
          </Stack>

          {revealedWebhookToken && (
            <Alert
              severity="warning"
              action={
                <Button
                  color="inherit"
                  size="small"
                  onClick={() => handleCopy(revealedWebhookToken, 'Token do webhook')}
                >
                  Copiar token
                </Button>
              }
            >
              <AlertTitle>Salve este token agora (exibido apenas uma vez)</AlertTitle>
              <Typography variant="body2" fontFamily="monospace">
                {revealedWebhookToken}
              </Typography>
            </Alert>
          )}
        </Stack>
      </Paper>

      <PaymentConfigAuditSection auditLogs={config?.auditLogs} />

      <ConfirmDialog
        open={confirmSaveOpen}
        title="Confirmar alteração da conta de recebimento?"
        description={`A nova chave Asaas (${environment === 'Production' ? 'Produção' : 'Sandbox'}) será validada em tempo real e criptografada no servidor. Todas as próximas cobranças da academia serão emitidas nesta conta.`}
        confirmLabel="Confirmar e salvar"
        isLoading={isBusy}
        onCancel={() => setConfirmSaveOpen(false)}
        onConfirm={handleConfirmSave}
      />

      <Dialog open={rotateDialogOpen} onClose={() => !isBusy && setRotateDialogOpen(false)} fullWidth maxWidth="xs">
        <DialogTitle>Rotacionar token do webhook</DialogTitle>
        <DialogContent>
          <Stack spacing={2} sx={{ mt: 1 }}>
            <Alert severity="warning">
              O token anterior deixará de funcionar imediatamente. Você precisará atualizar o novo
              token no painel do Asaas.
            </Alert>
            <TextField
              type="password"
              label="Sua senha atual de Administrador"
              value={rotatePassword}
              onChange={(e) => setRotatePassword(e.target.value)}
              fullWidth
              required
            />
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setRotateDialogOpen(false)} disabled={isBusy}>
            Cancelar
          </Button>
          <Button
            variant="contained"
            onClick={handleRotateWebhookToken}
            disabled={isBusy || !rotatePassword.trim()}
          >
            Gerar novo token
          </Button>
        </DialogActions>
      </Dialog>
    </Stack>
  );
}
