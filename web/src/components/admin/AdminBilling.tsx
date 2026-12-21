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
  FormControl,
  InputLabel,
  MenuItem,
  Paper,
  Select,
  Snackbar,
  Stack,
  Tab,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TablePagination,
  TableRow,
  Tabs,
  TextField,
  Typography,
} from '@mui/material';
import AddIcon from '@mui/icons-material/Add';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { AdminPaymentGatewayTab } from '@/components/admin/AdminPaymentGatewayTab';
import {
  EditSubscriptionDialog,
  StandaloneInvoiceDialog,
} from '@/components/admin/StandaloneInvoiceAndSubDialogs';
import { ConfirmDialog } from '@/components/ui/ConfirmDialog';
import {
  formatBrlFromCents,
  formatPtBrDate,
  normalizePaymentMethod,
  normalizePlanType,
} from '@/components/portal/formatters';
import { apiClient, ApiClientError } from '@/lib/api/client';
import type {
  CreatePlanRequest,
  CreateSubscriptionRequest,
  InvoiceDto,
  PlanDto,
  StudentDetailDto,
  SubscriptionDto,
  UpdatePlanRequest,
} from '@/lib/api/types';
import { useI18n } from '@/lib/i18n';
import { queryKeys } from '@/lib/query/queryKeys';

export interface AdminBillingProps {
  initialTab?: number;
}

export function AdminBilling({ initialTab = 0 }: AdminBillingProps) {
  const { t, translateApiError } = useI18n();
  const queryClient = useQueryClient();

  const [tab, setTab] = useState(initialTab);
  const [invoiceStatusFilter, setInvoiceStatusFilter] = useState<string>('All');
  const [snackbar, setSnackbar] = useState<{
    open: boolean;
    message: string;
    severity: 'success' | 'error';
  }>({ open: false, message: '', severity: 'success' });

  // Plan modal state
  const [planDialogOpen, setPlanDialogOpen] = useState(false);
  const [editingPlan, setEditingPlan] = useState<PlanDto | null>(null);
  const [planName, setPlanName] = useState('');
  const [planType, setPlanType] = useState<'Mensal' | 'Trimestral' | 'Anual'>('Mensal');
  const [planAmountReais, setPlanAmountReais] = useState('200.00');
  const [finePercent, setFinePercent] = useState('2');
  const [interestPercentMonth, setInterestPercentMonth] = useState('1');

  // Subscription modal state
  const [subDialogOpen, setSubDialogOpen] = useState(false);
  const [subStudentId, setSubStudentId] = useState('');
  const [subPlanId, setSubPlanId] = useState('');
  const [subPaymentMethod, setSubPaymentMethod] = useState<
    'BoletoBolix' | 'Pix' | 'CreditCardRecurring' | 'PosCard' | 'Cash'
  >('Pix');
  const [subDiscountReais, setSubDiscountReais] = useState('0');
  const [subDueDay, setSubDueDay] = useState('10');

  // Manual Pay, Waive & WhatsApp Resend dialogs
  const [payInvoice, setPayInvoice] = useState<InvoiceDto | null>(null);
  const [manualPayMethod, setManualPayMethod] = useState('Cash');
  const [waiveInvoice, setWaiveInvoice] = useState<InvoiceDto | null>(null);
  const [waiveReason, setWaiveReason] = useState('');
  const [resendInvoiceId, setResendInvoiceId] = useState<string | null>(null);
  const [standaloneOpen, setStandaloneOpen] = useState(false);
  const [editingSub, setEditingSub] = useState<SubscriptionDto | null>(null);
  const [cancelingSub, setCancelingSub] = useState<SubscriptionDto | null>(null);
  const [invoiceSearch, setInvoiceSearch] = useState('');
  const [invoiceMonthFilter, setInvoiceMonthFilter] = useState('');
  const [invoicePage, setInvoicePage] = useState(0);
  const [invoiceRowsPerPage, setInvoiceRowsPerPage] = useState(10);
  const [isBusy, setIsBusy] = useState(false);

  const { data: plans = [], isLoading: loadingPlans } = useQuery<PlanDto[]>({
    queryKey: queryKeys.adminPlans,
    queryFn: () => apiClient.get<PlanDto[]>('/api/plans'),
  });

  const { data: subscriptions = [], isLoading: loadingSubs } = useQuery<SubscriptionDto[]>({
    queryKey: queryKeys.adminSubscriptions,
    queryFn: () => apiClient.get<SubscriptionDto[]>('/api/subscriptions'),
  });

  const { data: students = [] } = useQuery<StudentDetailDto[]>({
    queryKey: queryKeys.adminStudents,
    queryFn: () => apiClient.get<StudentDetailDto[]>('/api/students'),
  });

  const invoicesPath =
    invoiceStatusFilter === 'All'
      ? '/api/invoices'
      : `/api/invoices?status=${encodeURIComponent(invoiceStatusFilter)}`;

  const { data: invoices = [], isLoading: loadingInvoices } = useQuery<InvoiceDto[]>({
    queryKey: queryKeys.adminInvoices(invoiceStatusFilter),
    queryFn: () => apiClient.get<InvoiceDto[]>(invoicesPath),
  });

  const notify = (message: string, severity: 'success' | 'error' = 'success') => {
    setSnackbar({ open: true, message, severity });
  };

  const handleError = (err: unknown) => {
    const msg =
      err instanceof ApiClientError
        ? translateApiError(err.errorCode, err.apiMessage)
        : t('errors.UNKNOWN_ERROR');
    notify(msg, 'error');
  };

  const handleConfirmCancelSub = async () => {
    if (!cancelingSub) return;
    setIsBusy(true);
    try {
      await apiClient.post(`/api/subscriptions/${cancelingSub.id}/cancel`, {
        reason: 'Assinatura cancelada pelo administrador',
        cancelOpenInvoices: true,
      });
      setCancelingSub(null);
      notify('Assinatura cancelada com sucesso.');
      await queryClient.invalidateQueries({ queryKey: queryKeys.adminSubscriptions });
      await queryClient.invalidateQueries({ queryKey: ['admin', 'invoices'] });
    } catch (err) {
      handleError(err);
    } finally {
      setIsBusy(false);
    }
  };

  const openCreatePlan = () => {
    setEditingPlan(null);
    setPlanName('');
    setPlanType('Mensal');
    setPlanAmountReais('200.00');
    setFinePercent('2');
    setInterestPercentMonth('1');
    setPlanDialogOpen(true);
  };

  const openEditPlan = (plan: PlanDto) => {
    setEditingPlan(plan);
    setPlanName(plan.name);
    const pt = normalizePlanType(plan.planType);
    setPlanType(pt === 'Trimestral' || pt === 'Anual' ? pt : 'Mensal');
    setPlanAmountReais((plan.amountCents / 100).toFixed(2));
    setFinePercent(String(plan.finePercent));
    setInterestPercentMonth(String(plan.interestPercentMonth));
    setPlanDialogOpen(true);
  };

  const handleSavePlan = async (event: React.FormEvent) => {
    event.preventDefault();
    setIsBusy(true);
    try {
      const amountCents = Math.round(Number(planAmountReais.replace(',', '.')) * 100);
      if (editingPlan) {
        const payload: UpdatePlanRequest = {
          name: planName.trim(),
          planType,
          amountCents,
          finePercent: Number(finePercent),
          interestPercentMonth: Number(interestPercentMonth),
          isActive: editingPlan.isActive,
        };
        await apiClient.put(`/api/plans/${editingPlan.id}`, payload);
      } else {
        const payload: CreatePlanRequest = {
          name: planName.trim(),
          planType,
          amountCents,
          finePercent: Number(finePercent),
          interestPercentMonth: Number(interestPercentMonth),
        };
        await apiClient.post('/api/plans', payload);
      }
      setPlanDialogOpen(false);
      notify(t('admin.billing.planSaved'));
      await queryClient.invalidateQueries({ queryKey: queryKeys.adminPlans });
    } catch (err) {
      handleError(err);
    } finally {
      setIsBusy(false);
    }
  };

  const handleCreateSubscription = async (event: React.FormEvent) => {
    event.preventDefault();
    if (!subStudentId || !subPlanId) return;
    setIsBusy(true);
    try {
      const payload: CreateSubscriptionRequest = {
        studentId: subStudentId,
        planId: subPlanId,
        paymentMethod: subPaymentMethod,
        discountCents: Math.round(Number(subDiscountReais.replace(',', '.')) * 100),
        dueDay: Number(subDueDay),
      };
      await apiClient.post('/api/subscriptions', payload);
      setSubDialogOpen(false);
      notify(t('admin.billing.subscriptionCreated'));
      await queryClient.invalidateQueries({ queryKey: queryKeys.adminSubscriptions });
      await queryClient.invalidateQueries({ queryKey: ['adminInvoices'] });
    } catch (err) {
      handleError(err);
    } finally {
      setIsBusy(false);
    }
  };

  const handleConfirmManualPay = async () => {
    if (!payInvoice) return;
    setIsBusy(true);
    try {
      await apiClient.post(`/api/invoices/${payInvoice.id}/pay-manual`, {
        paymentMethod: manualPayMethod,
        paidAmountCents: payInvoice.amountCents,
      });
      setPayInvoice(null);
      notify(t('admin.billing.payManualSuccess'));
      await queryClient.invalidateQueries({ queryKey: ['adminInvoices'] });
    } catch (err) {
      handleError(err);
    } finally {
      setIsBusy(false);
    }
  };

  const handleConfirmWaive = async () => {
    if (!waiveInvoice || !waiveReason.trim()) return;
    setIsBusy(true);
    try {
      await apiClient.post(`/api/invoices/${waiveInvoice.id}/waive`, {
        reason: waiveReason.trim(),
      });
      setWaiveInvoice(null);
      setWaiveReason('');
      notify(t('admin.billing.waiveSuccess'));
      await queryClient.invalidateQueries({ queryKey: ['adminInvoices'] });
    } catch (err) {
      handleError(err);
    } finally {
      setIsBusy(false);
    }
  };

  const handleResendWhatsapp = (invoiceId: string) => {
    setResendInvoiceId(invoiceId);
  };

  const handleSyncInvoice = async (invoiceId: string) => {
    setIsBusy(true);
    try {
      const updated = await apiClient.post<InvoiceDto>(`/api/invoices/${invoiceId}/sync-gateway`);
      notify(`Fatura sincronizada com o Asaas (Status: ${updated.status}).`);
      await queryClient.invalidateQueries({ queryKey: ['admin', 'invoices'] });
    } catch (err) {
      handleError(err);
    } finally {
      setIsBusy(false);
    }
  };

  const handleConfirmResendWhatsapp = async () => {
    if (!resendInvoiceId) return;
    setIsBusy(true);
    try {
      await apiClient.post(`/api/invoices/${resendInvoiceId}/resend-whatsapp`);
      setResendInvoiceId(null);
      notify(t('admin.billing.whatsappResent'));
    } catch (err) {
      handleError(err);
    } finally {
      setIsBusy(false);
    }
  };

  return (
    <Box sx={{ maxWidth: 1280, mx: 'auto' }}>
      <Typography variant="h4" sx={{ mb: 3 }}>
        {t('admin.billing.title')}
      </Typography>

      <Paper variant="outlined">
        <Tabs
          value={tab}
          onChange={(_, next: number) => setTab(next)}
          sx={{ borderBottom: 1, borderColor: 'divider' }}
        >
          <Tab label={t('admin.billing.tabPlans')} />
          <Tab label={t('admin.billing.tabSubscriptions')} />
          <Tab label={t('admin.billing.tabInvoices')} />
          <Tab label="Gateway de Pagamento" />
        </Tabs>

        <Box sx={{ p: 3 }}>
          {tab === 0 && (
            <Stack spacing={2}>
              <Box sx={{ display: 'flex', justifyContent: 'flex-end' }}>
                <Button variant="contained" startIcon={<AddIcon />} onClick={openCreatePlan}>
                  {t('admin.billing.addPlan')}
                </Button>
              </Box>
              {loadingPlans ? (
                <CircularProgress />
              ) : plans.length === 0 ? (
                <Alert severity="info">{t('admin.billing.noPlans')}</Alert>
              ) : (
                <TableContainer component={Paper} variant="outlined">
                  <Table size="small">
                    <TableHead>
                      <TableRow>
                        <TableCell>{t('admin.billing.planName')}</TableCell>
                        <TableCell>{t('admin.billing.planType')}</TableCell>
                        <TableCell>{t('admin.dashboard.colAmount')}</TableCell>
                        <TableCell>{t('admin.billing.finePercent')}</TableCell>
                        <TableCell>{t('admin.billing.interestPercent')}</TableCell>
                        <TableCell align="right">{t('admin.students.colActions')}</TableCell>
                      </TableRow>
                    </TableHead>
                    <TableBody>
                      {plans.map((plan) => (
                        <TableRow key={plan.id} hover>
                          <TableCell>{plan.name}</TableCell>
                          <TableCell>{normalizePlanType(plan.planType)}</TableCell>
                          <TableCell>{formatBrlFromCents(plan.amountCents)}</TableCell>
                          <TableCell>{plan.finePercent}%</TableCell>
                          <TableCell>{plan.interestPercentMonth}%</TableCell>
                          <TableCell align="right">
                            <Button size="small" variant="outlined" onClick={() => openEditPlan(plan)}>
                              {t('common.edit')}
                            </Button>
                          </TableCell>
                        </TableRow>
                      ))}
                    </TableBody>
                  </Table>
                </TableContainer>
              )}
            </Stack>
          )}

          {tab === 1 && (
            <Stack spacing={2}>
              <Box sx={{ display: 'flex', justifyContent: 'flex-end' }}>
                <Button
                  variant="contained"
                  startIcon={<AddIcon />}
                  onClick={() => setSubDialogOpen(true)}
                >
                  {t('admin.billing.addSubscription')}
                </Button>
              </Box>
              {loadingSubs ? (
                <CircularProgress />
              ) : subscriptions.length === 0 ? (
                <Alert severity="info">{t('admin.billing.noSubscriptions')}</Alert>
              ) : (
                <TableContainer component={Paper} variant="outlined">
                  <Table size="small">
                    <TableHead>
                      <TableRow>
                        <TableCell>{t('admin.billing.selectStudent')}</TableCell>
                        <TableCell>{t('admin.billing.paymentMethod')}</TableCell>
                        <TableCell>{t('admin.dashboard.colAmount')}</TableCell>
                        <TableCell>{t('admin.billing.dueDay')}</TableCell>
                        <TableCell>{t('admin.dashboard.colStatus')}</TableCell>
                        <TableCell align="right">{t('admin.students.colActions')}</TableCell>
                      </TableRow>
                    </TableHead>
                    <TableBody>
                      {subscriptions.map((sub) => {
                        const studentName =
                          students.find((s) => s.id === sub.studentId)?.fullName ?? sub.studentId;
                        const isActiveSub = sub.status === 'Active';
                        return (
                          <TableRow key={sub.id} hover>
                            <TableCell>{studentName}</TableCell>
                            <TableCell>{normalizePaymentMethod(sub.paymentMethod)}</TableCell>
                            <TableCell>{formatBrlFromCents(sub.netAmountCents)}</TableCell>
                            <TableCell>{sub.dueDay}</TableCell>
                            <TableCell>
                              <Chip
                                size="small"
                                color={isActiveSub ? 'success' : 'default'}
                                label={sub.status}
                              />
                            </TableCell>
                            <TableCell align="right">
                              {isActiveSub && (
                                <Stack direction="row" spacing={0.75} justifyContent="flex-end">
                                  <Button
                                    size="small"
                                    variant="outlined"
                                    onClick={() => setEditingSub(sub)}
                                  >
                                    {t('common.edit')}
                                  </Button>
                                  <Button
                                    size="small"
                                    variant="outlined"
                                    color="error"
                                    onClick={() => setCancelingSub(sub)}
                                  >
                                    Cancelar
                                  </Button>
                                </Stack>
                              )}
                            </TableCell>
                          </TableRow>
                        );
                      })}
                    </TableBody>
                  </Table>
                </TableContainer>
              )}
            </Stack>
          )}

          {tab === 2 && (() => {
            const filteredInvoices = invoices.filter((inv) => {
              if (invoiceMonthFilter && !inv.dueDate.startsWith(invoiceMonthFilter)) {
                return false;
              }
              if (!invoiceSearch.trim()) {
                return true;
              }
              const q = invoiceSearch.trim().toLowerCase();
              const studentName =
                students.find((s) => s.id === inv.studentId)?.fullName.toLowerCase() ?? '';
              return (
                studentName.includes(q) ||
                (inv.description?.toLowerCase().includes(q) ?? false)
              );
            });
            const pagedInvoices = filteredInvoices.slice(
              invoicePage * invoiceRowsPerPage,
              invoicePage * invoiceRowsPerPage + invoiceRowsPerPage
            );

            return (
            <Stack spacing={2}>
              <Stack
                direction={{ xs: 'column', sm: 'row' }}
                spacing={2}
                justifyContent="space-between"
                alignItems={{ sm: 'center' }}
              >
                <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
                  <FormControl size="small" sx={{ minWidth: 180 }}>
                    <InputLabel id="invoice-status-filter-label">
                      {t('admin.billing.filterStatus')}
                    </InputLabel>
                    <Select
                      labelId="invoice-status-filter-label"
                      label={t('admin.billing.filterStatus')}
                      value={invoiceStatusFilter}
                      onChange={(e) => {
                        setInvoiceStatusFilter(e.target.value);
                        setInvoicePage(0);
                      }}
                    >
                      <MenuItem value="All">{t('admin.billing.filterAll')}</MenuItem>
                      <MenuItem value="Pending">{t('portal.financial.invoiceStatus.Pending')}</MenuItem>
                      <MenuItem value="Overdue">{t('portal.financial.invoiceStatus.Overdue')}</MenuItem>
                      <MenuItem value="Paid">{t('portal.financial.invoiceStatus.Paid')}</MenuItem>
                      <MenuItem value="Waived">{t('portal.financial.invoiceStatus.Waived')}</MenuItem>
                      <MenuItem value="Canceled">
                        {t('portal.financial.invoiceStatus.Canceled')}
                      </MenuItem>
                    </Select>
                  </FormControl>
                  <TextField
                    size="small"
                    type="month"
                    label="Mês de vencimento"
                    value={invoiceMonthFilter}
                    onChange={(e) => {
                      setInvoiceMonthFilter(e.target.value);
                      setInvoicePage(0);
                    }}
                    slotProps={{ inputLabel: { shrink: true } }}
                  />
                  <TextField
                    size="small"
                    label="Buscar aluno ou descrição"
                    value={invoiceSearch}
                    onChange={(e) => {
                      setInvoiceSearch(e.target.value);
                      setInvoicePage(0);
                    }}
                  />
                </Stack>
                <Button
                  variant="contained"
                  startIcon={<AddIcon />}
                  onClick={() => setStandaloneOpen(true)}
                >
                  Cobrança avulsa
                </Button>
              </Stack>

              {loadingInvoices ? (
                <CircularProgress />
              ) : filteredInvoices.length === 0 ? (
                <Alert severity="info">{t('admin.billing.noInvoices')}</Alert>
              ) : (
                <Paper variant="outlined">
                  <TableContainer>
                    <Table size="small">
                      <TableHead>
                        <TableRow>
                          <TableCell>{t('admin.dashboard.colDueDate')}</TableCell>
                          <TableCell>Descrição</TableCell>
                          <TableCell>{t('admin.dashboard.colAmount')}</TableCell>
                          <TableCell>{t('admin.dashboard.colStatus')}</TableCell>
                          <TableCell align="right">{t('admin.students.colActions')}</TableCell>
                        </TableRow>
                      </TableHead>
                      <TableBody>
                        {pagedInvoices.map((inv) => {
                          const isOpen = inv.status === 'Pending' || inv.status === 'Overdue';
                          return (
                            <TableRow key={inv.id} hover>
                              <TableCell>{formatPtBrDate(inv.dueDate)}</TableCell>
                              <TableCell>{inv.description || 'Mensalidade'}</TableCell>
                              <TableCell>{formatBrlFromCents(inv.amountCents)}</TableCell>
                            <TableCell>
                              <Chip
                                size="small"
                                color={
                                  inv.status === 'Paid'
                                    ? 'success'
                                    : inv.status === 'Overdue'
                                      ? 'error'
                                      : inv.status === 'Pending'
                                        ? 'warning'
                                        : 'default'
                                }
                                label={t(`portal.financial.invoiceStatus.${inv.status}`)}
                              />
                            </TableCell>
                            <TableCell align="right">
                              {isOpen && (
                                <Stack direction="row" spacing={0.75} justifyContent="flex-end">
                                  <Button
                                    size="small"
                                    variant="contained"
                                    color="success"
                                    onClick={() => {
                                      setPayInvoice(inv);
                                      setManualPayMethod('Cash');
                                    }}
                                  >
                                    {t('admin.billing.payManual')}
                                  </Button>
                                  <Button
                                    size="small"
                                    variant="outlined"
                                    onClick={() => {
                                      setWaiveInvoice(inv);
                                      setWaiveReason('');
                                    }}
                                  >
                                    {t('admin.billing.waive')}
                                  </Button>
                                  {inv.externalChargeId && (
                                    <Button
                                      size="small"
                                      variant="outlined"
                                      color="info"
                                      disabled={isBusy}
                                      onClick={() => handleSyncInvoice(inv.id)}
                                    >
                                      Sincronizar
                                    </Button>
                                  )}
                                  <Button
                                    size="small"
                                    variant="outlined"
                                    onClick={() => handleResendWhatsapp(inv.id)}
                                  >
                                    {t('admin.billing.resendWhatsapp')}
                                  </Button>
                                </Stack>
                              )}
                            </TableCell>
                          </TableRow>
                        );
                      })}
                    </TableBody>
                  </Table>
                </TableContainer>
                  <TablePagination
                    component="div"
                    count={filteredInvoices.length}
                    page={invoicePage}
                    onPageChange={(_e, nextPage) => setInvoicePage(nextPage)}
                    rowsPerPage={invoiceRowsPerPage}
                    onRowsPerPageChange={(e) => {
                      setInvoiceRowsPerPage(Number.parseInt(e.target.value, 10));
                      setInvoicePage(0);
                    }}
                    rowsPerPageOptions={[10, 25, 50]}
                    labelRowsPerPage="Por página"
                  />
                </Paper>
              )}
            </Stack>
            );
          })()}

          {tab === 3 && <AdminPaymentGatewayTab onNotify={notify} />}
        </Box>
      </Paper>

      <Dialog open={planDialogOpen} onClose={() => !isBusy && setPlanDialogOpen(false)} fullWidth maxWidth="xs">
        <form onSubmit={handleSavePlan}>
          <DialogTitle>
            {editingPlan ? t('admin.billing.editPlan') : t('admin.billing.addPlan')}
          </DialogTitle>
          <DialogContent>
            <Stack spacing={2} sx={{ mt: 1 }}>
              <TextField
                label={t('admin.billing.planName')}
                value={planName}
                onChange={(e) => setPlanName(e.target.value)}
                required
                fullWidth
              />
              <FormControl fullWidth>
                <InputLabel id="plan-type-label">{t('admin.billing.planType')}</InputLabel>
                <Select
                  labelId="plan-type-label"
                  label={t('admin.billing.planType')}
                  value={planType}
                  onChange={(e) =>
                    setPlanType(e.target.value as 'Mensal' | 'Trimestral' | 'Anual')
                  }
                >
                  <MenuItem value="Mensal">{t('enrollment.personal.plans.Mensal')}</MenuItem>
                  <MenuItem value="Trimestral">{t('enrollment.personal.plans.Trimestral')}</MenuItem>
                  <MenuItem value="Anual">{t('enrollment.personal.plans.Anual')}</MenuItem>
                </Select>
              </FormControl>
              <TextField
                label={t('admin.billing.amountReais')}
                value={planAmountReais}
                onChange={(e) => setPlanAmountReais(e.target.value)}
                required
                fullWidth
              />
              <TextField
                label={t('admin.billing.finePercent')}
                type="number"
                value={finePercent}
                onChange={(e) => setFinePercent(e.target.value)}
                fullWidth
              />
              <TextField
                label={t('admin.billing.interestPercent')}
                type="number"
                value={interestPercentMonth}
                onChange={(e) => setInterestPercentMonth(e.target.value)}
                fullWidth
              />
            </Stack>
          </DialogContent>
          <DialogActions>
            <Button onClick={() => setPlanDialogOpen(false)} disabled={isBusy}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" variant="contained" disabled={isBusy}>
              {t('common.save')}
            </Button>
          </DialogActions>
        </form>
      </Dialog>

      <Dialog open={subDialogOpen} onClose={() => !isBusy && setSubDialogOpen(false)} fullWidth maxWidth="xs">
        <form onSubmit={handleCreateSubscription}>
          <DialogTitle>{t('admin.billing.addSubscription')}</DialogTitle>
          <DialogContent>
            <Stack spacing={2} sx={{ mt: 1 }}>
              <FormControl fullWidth required>
                <InputLabel id="sub-student-label">{t('admin.billing.selectStudent')}</InputLabel>
                <Select
                  labelId="sub-student-label"
                  label={t('admin.billing.selectStudent')}
                  value={subStudentId}
                  onChange={(e) => setSubStudentId(e.target.value)}
                >
                  {students.map((s) => (
                    <MenuItem key={s.id} value={s.id}>
                      {s.fullName}
                    </MenuItem>
                  ))}
                </Select>
              </FormControl>
              <FormControl fullWidth required>
                <InputLabel id="sub-plan-label">{t('admin.billing.selectPlan')}</InputLabel>
                <Select
                  labelId="sub-plan-label"
                  label={t('admin.billing.selectPlan')}
                  value={subPlanId}
                  onChange={(e) => setSubPlanId(e.target.value)}
                >
                  {plans.map((p) => (
                    <MenuItem key={p.id} value={p.id}>
                      {p.name} ({formatBrlFromCents(p.amountCents)})
                    </MenuItem>
                  ))}
                </Select>
              </FormControl>
              <FormControl fullWidth>
                <InputLabel id="sub-method-label">{t('admin.billing.paymentMethod')}</InputLabel>
                <Select
                  labelId="sub-method-label"
                  label={t('admin.billing.paymentMethod')}
                  value={subPaymentMethod}
                  onChange={(e) =>
                    setSubPaymentMethod(
                      e.target.value as
                        | 'BoletoBolix'
                        | 'Pix'
                        | 'CreditCardRecurring'
                        | 'PosCard'
                        | 'Cash'
                    )
                  }
                >
                  <MenuItem value="BoletoBolix">
                    {t('enrollment.personal.paymentMethods.BoletoBolix')}
                  </MenuItem>
                  <MenuItem value="Pix">{t('enrollment.personal.paymentMethods.Pix')}</MenuItem>
                  <MenuItem value="CreditCardRecurring">
                    {t('enrollment.personal.paymentMethods.CreditCardRecurring')}
                  </MenuItem>
                  <MenuItem value="PosCard">
                    {t('enrollment.personal.paymentMethods.PosCard')}
                  </MenuItem>
                  <MenuItem value="Cash">{t('enrollment.personal.paymentMethods.Cash')}</MenuItem>
                </Select>
              </FormControl>
              <TextField
                label={t('admin.billing.discountReais')}
                value={subDiscountReais}
                onChange={(e) => setSubDiscountReais(e.target.value)}
                fullWidth
              />
              <TextField
                label={t('admin.billing.dueDay')}
                type="number"
                value={subDueDay}
                onChange={(e) => setSubDueDay(e.target.value)}
                fullWidth
              />
            </Stack>
          </DialogContent>
          <DialogActions>
            <Button onClick={() => setSubDialogOpen(false)} disabled={isBusy}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" variant="contained" disabled={isBusy}>
              {t('common.save')}
            </Button>
          </DialogActions>
        </form>
      </Dialog>

      <Dialog open={Boolean(payInvoice)} onClose={() => !isBusy && setPayInvoice(null)} fullWidth maxWidth="xs">
        <DialogTitle>{t('admin.billing.payManualDialogTitle')}</DialogTitle>
        <DialogContent>
          <FormControl fullWidth sx={{ mt: 1 }}>
            <InputLabel id="manual-pay-method-label">
              {t('admin.billing.payManualMethodLabel')}
            </InputLabel>
            <Select
              labelId="manual-pay-method-label"
              label={t('admin.billing.payManualMethodLabel')}
              value={manualPayMethod}
              onChange={(e) => setManualPayMethod(e.target.value)}
            >
              <MenuItem value="Cash">{t('enrollment.personal.paymentMethods.Cash')}</MenuItem>
              <MenuItem value="PosCard">{t('enrollment.personal.paymentMethods.PosCard')}</MenuItem>
              <MenuItem value="Pix">{t('enrollment.personal.paymentMethods.Pix')}</MenuItem>
            </Select>
          </FormControl>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setPayInvoice(null)} disabled={isBusy}>
            {t('common.cancel')}
          </Button>
          <Button
            variant="contained"
            color="success"
            onClick={handleConfirmManualPay}
            disabled={isBusy}
            startIcon={isBusy ? <CircularProgress size={16} color="inherit" /> : undefined}
          >
            {t('common.confirm')}
          </Button>
        </DialogActions>
      </Dialog>

      <Dialog open={Boolean(waiveInvoice)} onClose={() => !isBusy && setWaiveInvoice(null)} fullWidth maxWidth="xs">
        <DialogTitle>{t('admin.billing.waiveDialogTitle')}</DialogTitle>
        <DialogContent>
          <TextField
            label={t('admin.billing.waiveReasonLabel')}
            value={waiveReason}
            onChange={(e) => setWaiveReason(e.target.value)}
            fullWidth
            required
            sx={{ mt: 1 }}
          />
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setWaiveInvoice(null)} disabled={isBusy}>
            {t('common.cancel')}
          </Button>
          <Button
            variant="contained"
            onClick={handleConfirmWaive}
            disabled={isBusy || !waiveReason.trim()}
            startIcon={isBusy ? <CircularProgress size={16} color="inherit" /> : undefined}
          >
            {t('common.confirm')}
          </Button>
        </DialogActions>
      </Dialog>

      <ConfirmDialog
        open={Boolean(resendInvoiceId)}
        title="Reenviar cobrança via WhatsApp?"
        description="Uma nova mensagem de cobrança será enviada para o WhatsApp cadastrado do aluno ou responsável."
        confirmLabel="Confirmar"
        isLoading={isBusy}
        onCancel={() => setResendInvoiceId(null)}
        onConfirm={handleConfirmResendWhatsapp}
      />

      <ConfirmDialog
        open={Boolean(cancelingSub)}
        title="Cancelar assinatura?"
        description="A assinatura será cancelada e todas as faturas em aberto vinculadas a ela também serão canceladas."
        confirmLabel="Cancelar assinatura"
        confirmColor="error"
        isLoading={isBusy}
        onCancel={() => setCancelingSub(null)}
        onConfirm={handleConfirmCancelSub}
      />

      <StandaloneInvoiceDialog
        open={standaloneOpen}
        students={students}
        onClose={() => setStandaloneOpen(false)}
        onSuccess={async (msg) => {
          notify(msg);
          await queryClient.invalidateQueries({ queryKey: ['admin', 'invoices'] });
        }}
        onError={handleError}
      />

      <EditSubscriptionDialog
        subscription={editingSub}
        plans={plans}
        onClose={() => setEditingSub(null)}
        onSuccess={async (msg) => {
          notify(msg);
          await queryClient.invalidateQueries({ queryKey: queryKeys.adminSubscriptions });
        }}
        onError={handleError}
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
