import React from 'react';
import { Linking, StyleSheet, View } from 'react-native';
import { Button, Card, Divider, Text, useTheme } from 'react-native-paper';
import { formatCurrencyBrl, formatDateBr } from '@dojomaster/shared/formatters';
import { translate } from '@dojomaster/shared/i18n';
import type { InvoiceDto, MemberProfileDto } from '@dojomaster/shared/types';
import { copyTextToClipboard } from '@/adapters/deviceActions';
import { EmptyState } from '@/components/ui/StateViews';
import { StatusChip, type StatusChipTone } from '@/components/ui/StatusChip';

export interface FinancialTabProps {
  profile: MemberProfileDto;
  onNotify: (message: string) => void;
}

function getInvoiceStatusTone(status: string): StatusChipTone {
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
      return 'neutral';
  }
}

function getInvoiceStatusLabel(status: string): string {
  const key = `portal.financial.invoiceStatus.${status}`;
  const translated = translate(key);
  return translated === key ? status : translated;
}

function resolveFinancialOverview(profile: MemberProfileDto) {
  const allInvoices: InvoiceDto[] =
    profile.invoices && profile.invoices.length > 0
      ? profile.invoices
      : (profile.financialSummary?.openInvoices ?? profile.openInvoices ?? []);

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

  return { allInvoices, openInvoices, overdueCount, openCount, isUpToDate };
}

function resolveBanner(overdueCount: number, openCount: number, isUpToDate: boolean): {
  tone: StatusChipTone;
  title: string;
  body: string;
} {
  if (overdueCount > 0) {
    return {
      tone: 'error',
      title: translate('portal.financial.statusOverdueTitle'),
      body: translate('portal.financial.statusOverdueBody', { count: overdueCount }),
    };
  }

  if (!isUpToDate) {
    return {
      tone: 'warning',
      title: translate('portal.financial.statusPendingTitle'),
      body: translate('portal.financial.statusPendingBody', { count: openCount }),
    };
  }

  return {
    tone: 'success',
    title: translate('portal.financial.statusUpToDateTitle'),
    body: translate('portal.financial.statusUpToDateBody'),
  };
}

export function FinancialTab({ profile, onNotify }: Readonly<FinancialTabProps>) {
  const theme = useTheme();
  const { allInvoices, openInvoices, overdueCount, openCount, isUpToDate } =
    resolveFinancialOverview(profile);
  const banner = resolveBanner(overdueCount, openCount, isUpToDate);

  const handleCopy = async (value: string, successKey: string) => {
    try {
      await copyTextToClipboard(value);
      onNotify(translate(successKey));
    } catch {
      onNotify(translate('portal.financial.copyFailed'));
    }
  };

  const handleOpenBoleto = async (url: string) => {
    try {
      await Linking.openURL(url);
    } catch {
      onNotify(translate('mobile.openBoletoError'));
    }
  };

  return (
    <View style={styles.container} testID="financial-tab">
      <Card mode="outlined" style={styles.card}>
        <Card.Content style={styles.bannerContent}>
          <StatusChip label={banner.title} tone={banner.tone} testID="financial-status-chip" />
          <Text variant="bodyMedium" style={{ color: theme.colors.onSurfaceVariant }}>
            {banner.body}
          </Text>
        </Card.Content>
      </Card>

      <Text variant="titleMedium" style={styles.sectionTitle}>
        {translate('portal.financial.openInvoicesTitle')}
      </Text>

      {openInvoices.length === 0 ? (
        <EmptyState
          title={translate('portal.financial.noOpenInvoices')}
          testID="empty-open-invoices"
        />
      ) : (
        <View style={styles.list}>
          {openInvoices.map((invoice) => (
            <Card key={invoice.id} mode="outlined" style={styles.card} testID={`open-invoice-${invoice.id}`}>
              <Card.Content style={styles.invoiceContent}>
                <View style={styles.invoiceHeader}>
                  <Text variant="titleMedium" style={styles.amount}>
                    {formatCurrencyBrl(invoice.amountCents)}
                  </Text>
                  <StatusChip
                    label={getInvoiceStatusLabel(invoice.status)}
                    tone={getInvoiceStatusTone(invoice.status)}
                  />
                </View>
                <Text variant="bodySmall" style={{ color: theme.colors.onSurfaceVariant }}>
                  {translate('portal.financial.dueDateLabel')}: {formatDateBr(invoice.dueDate)}
                </Text>

                <View style={styles.actionsRow}>
                  {invoice.pixCopyPaste ? (
                    <Button
                      mode="contained"
                      compact
                      icon="qrcode"
                      testID={`button-copy-pix-${invoice.id}`}
                      onPress={() => handleCopy(invoice.pixCopyPaste!, 'portal.financial.pixCopied')}
                    >
                      {translate('portal.financial.copyPix')}
                    </Button>
                  ) : null}

                  {invoice.boletoBarcode ? (
                    <Button
                      mode="outlined"
                      compact
                      icon="content-copy"
                      testID={`button-copy-barcode-${invoice.id}`}
                      onPress={() =>
                        handleCopy(invoice.boletoBarcode!, 'portal.financial.barcodeCopied')
                      }
                    >
                      {translate('portal.financial.copyBarcode')}
                    </Button>
                  ) : null}

                  {invoice.boletoUrl ? (
                    <Button
                      mode="outlined"
                      compact
                      icon="open-in-new"
                      testID={`button-open-boleto-${invoice.id}`}
                      onPress={() => handleOpenBoleto(invoice.boletoUrl!)}
                    >
                      {translate('portal.financial.openBoleto')}
                    </Button>
                  ) : null}
                </View>
              </Card.Content>
            </Card>
          ))}
        </View>
      )}

      <Text variant="titleMedium" style={styles.sectionTitle}>
        {translate('portal.financial.historyTitle')}
      </Text>

      {allInvoices.length === 0 ? (
        <EmptyState
          title={translate('portal.financial.noHistory')}
          testID="empty-invoice-history"
        />
      ) : (
        <Card mode="outlined" style={styles.card}>
          <Card.Content style={styles.historyList}>
            {allInvoices.map((invoice, index) => (
              <View key={invoice.id}>
                {index > 0 ? <Divider style={styles.divider} /> : null}
                <View style={styles.historyRow} testID={`history-invoice-${invoice.id}`}>
                  <View style={styles.historyInfo}>
                    <Text variant="bodyMedium" style={styles.amount}>
                      {formatCurrencyBrl(invoice.amountCents)}
                    </Text>
                    <Text variant="bodySmall" style={{ color: theme.colors.onSurfaceVariant }}>
                      {translate('portal.financial.colDueDate')}: {formatDateBr(invoice.dueDate)}
                    </Text>
                    {invoice.paidAtUtc ? (
                      <Text variant="bodySmall" style={{ color: theme.colors.onSurfaceVariant }}>
                        {translate('portal.financial.colPaidAt')}: {formatDateBr(invoice.paidAtUtc)}
                      </Text>
                    ) : null}
                  </View>
                  <StatusChip
                    label={getInvoiceStatusLabel(invoice.status)}
                    tone={getInvoiceStatusTone(invoice.status)}
                  />
                </View>
              </View>
            ))}
          </Card.Content>
        </Card>
      )}
    </View>
  );
}

const styles = StyleSheet.create({
  container: {
    gap: 12,
  },
  card: {
    borderRadius: 12,
  },
  bannerContent: {
    gap: 8,
  },
  sectionTitle: {
    fontWeight: '700',
    marginTop: 4,
  },
  list: {
    gap: 10,
  },
  invoiceContent: {
    gap: 8,
  },
  invoiceHeader: {
    flexDirection: 'row',
    justifyContent: 'space-between',
    alignItems: 'center',
    gap: 8,
  },
  amount: {
    fontWeight: '700',
  },
  actionsRow: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: 8,
    marginTop: 4,
  },
  historyList: {
    gap: 8,
  },
  historyRow: {
    flexDirection: 'row',
    justifyContent: 'space-between',
    alignItems: 'center',
    gap: 8,
  },
  historyInfo: {
    flex: 1,
    gap: 2,
  },
  divider: {
    marginVertical: 8,
  },
});
