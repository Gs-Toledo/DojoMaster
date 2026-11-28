'use client';

import React from 'react';
import {
  Alert,
  AlertTitle,
  Box,
  Button,
  Card,
  CardContent,
  Chip,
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
import ContentCopyIcon from '@mui/icons-material/ContentCopy';
import OpenInNewIcon from '@mui/icons-material/OpenInNew';
import PixIcon from '@mui/icons-material/Pix';
import type { InvoiceDto, MemberProfileDto } from '@/lib/api/types';
import { useI18n } from '@/lib/i18n';
import { formatBrlFromCents, formatPtBrDate } from './formatters';

export interface FinancialTabProps {
  profile: MemberProfileDto;
  onNotify: (message: string, severity?: 'success' | 'error' | 'info' | 'warning') => void;
}

function getInvoiceStatusColor(
  status: string
): 'default' | 'success' | 'warning' | 'error' | 'info' {
  switch (status) {
    case 'Paid':
      return 'success';
    case 'Overdue':
      return 'error';
    case 'Pending':
      return 'warning';
    case 'Waived':
      return 'info';
    default:
      return 'default';
  }
}

export function FinancialTab({ profile, onNotify }: FinancialTabProps) {
  const { t } = useI18n();

  const allInvoices: InvoiceDto[] =
    profile.invoices && profile.invoices.length > 0
      ? profile.invoices
      : profile.financialSummary?.openInvoices ?? profile.openInvoices ?? [];

  const openInvoices: InvoiceDto[] =
    profile.financialSummary?.openInvoices ??
    profile.openInvoices ??
    allInvoices.filter((inv) => inv.status === 'Pending' || inv.status === 'Overdue');

  const overdueCount =
    profile.financialSummary?.overdueInvoicesCount ??
    profile.overdueInvoicesCount ??
    openInvoices.filter((inv) => inv.status === 'Overdue').length;

  const openCount =
    profile.financialSummary?.openInvoicesCount ??
    profile.openInvoicesCount ??
    openInvoices.length;

  const isUpToDate =
    overdueCount === 0 &&
    openCount === 0 &&
    (profile.financialSummary?.isUpToDate ?? profile.isUpToDate ?? true);

  const handleCopyText = async (value: string, successKey: string) => {
    try {
      if (typeof navigator !== 'undefined' && navigator.clipboard?.writeText) {
        await navigator.clipboard.writeText(value);
        onNotify(t(successKey), 'success');
        return;
      }
      onNotify(t('portal.financial.copyFailed'), 'warning');
    } catch {
      onNotify(t('portal.financial.copyFailed'), 'warning');
    }
  };

  const bannerSeverity = overdueCount > 0 ? 'error' : !isUpToDate ? 'warning' : 'success';
  const bannerTitle =
    overdueCount > 0
      ? t('portal.financial.statusOverdueTitle')
      : !isUpToDate
        ? t('portal.financial.statusPendingTitle')
        : t('portal.financial.statusUpToDateTitle');
  const bannerBody =
    overdueCount > 0
      ? t('portal.financial.statusOverdueBody', { count: overdueCount })
      : !isUpToDate
        ? t('portal.financial.statusPendingBody', { count: openCount })
        : t('portal.financial.statusUpToDateBody');

  return (
    <Stack spacing={3}>
      <Alert severity={bannerSeverity}>
        <AlertTitle>{bannerTitle}</AlertTitle>
        {bannerBody}
      </Alert>

      <Box>
        <Typography variant="h6" sx={{ mb: 1.5 }}>
          {t('portal.financial.openInvoicesTitle')}
        </Typography>

        {openInvoices.length === 0 ? (
          <Alert severity="info">{t('portal.financial.noOpenInvoices')}</Alert>
        ) : (
          <Stack spacing={2}>
            {openInvoices.map((invoice) => {
              const statusLabel = t(`portal.financial.invoiceStatus.${invoice.status}`);
              return (
                <Card key={invoice.id} variant="outlined">
                  <CardContent>
                    <Stack
                      direction={{ xs: 'column', sm: 'row' }}
                      justifyContent="space-between"
                      alignItems={{ xs: 'flex-start', sm: 'center' }}
                      spacing={2}
                    >
                      <Box>
                        <Stack direction="row" spacing={1} alignItems="center" sx={{ mb: 0.5 }}>
                          <Typography variant="h6" fontWeight={700}>
                            {formatBrlFromCents(invoice.amountCents)}
                          </Typography>
                          <Chip
                            size="small"
                            color={getInvoiceStatusColor(invoice.status)}
                            label={statusLabel}
                          />
                        </Stack>
                        <Typography variant="body2" color="text.secondary">
                          {t('portal.financial.dueDateLabel')}: {formatPtBrDate(invoice.dueDate)}
                        </Typography>
                      </Box>

                      <Stack direction="row" spacing={1} useFlexGap flexWrap="wrap">
                        {invoice.boletoUrl && (
                          <Button
                            variant="outlined"
                            size="small"
                            component="a"
                            href={invoice.boletoUrl}
                            target="_blank"
                            rel="noopener noreferrer"
                            startIcon={<OpenInNewIcon />}
                          >
                            {t('portal.financial.openBoleto')}
                          </Button>
                        )}
                        {invoice.boletoBarcode && (
                          <Button
                            variant="outlined"
                            size="small"
                            startIcon={<ContentCopyIcon />}
                            onClick={() =>
                              handleCopyText(
                                invoice.boletoBarcode!,
                                'portal.financial.barcodeCopied'
                              )
                            }
                          >
                            {t('portal.financial.copyBarcode')}
                          </Button>
                        )}
                        {invoice.pixCopyPaste && (
                          <Button
                            variant="contained"
                            size="small"
                            startIcon={<PixIcon />}
                            onClick={() =>
                              handleCopyText(invoice.pixCopyPaste!, 'portal.financial.pixCopied')
                            }
                          >
                            {t('portal.financial.copyPix')}
                          </Button>
                        )}
                      </Stack>
                    </Stack>
                  </CardContent>
                </Card>
              );
            })}
          </Stack>
        )}
      </Box>

      <Box>
        <Typography variant="h6" sx={{ mb: 1.5 }}>
          {t('portal.financial.historyTitle')}
        </Typography>

        {allInvoices.length === 0 ? (
          <Alert severity="info">{t('portal.financial.noHistory')}</Alert>
        ) : (
          <TableContainer component={Paper} variant="outlined">
            <Table size="small">
              <TableHead>
                <TableRow>
                  <TableCell>{t('portal.financial.colDueDate')}</TableCell>
                  <TableCell>{t('portal.financial.colAmount')}</TableCell>
                  <TableCell>{t('portal.financial.colPaidAmount')}</TableCell>
                  <TableCell>{t('portal.financial.colStatus')}</TableCell>
                  <TableCell>{t('portal.financial.colPaidAt')}</TableCell>
                </TableRow>
              </TableHead>
              <TableBody>
                {allInvoices.map((invoice) => (
                  <TableRow key={invoice.id} hover>
                    <TableCell>{formatPtBrDate(invoice.dueDate)}</TableCell>
                    <TableCell>{formatBrlFromCents(invoice.amountCents)}</TableCell>
                    <TableCell>
                      {invoice.paidAmountCents != null
                        ? formatBrlFromCents(invoice.paidAmountCents)
                        : '—'}
                    </TableCell>
                    <TableCell>
                      <Chip
                        size="small"
                        color={getInvoiceStatusColor(invoice.status)}
                        label={t(`portal.financial.invoiceStatus.${invoice.status}`)}
                      />
                    </TableCell>
                    <TableCell>{formatPtBrDate(invoice.paidAtUtc)}</TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </TableContainer>
        )}
      </Box>
    </Stack>
  );
}
