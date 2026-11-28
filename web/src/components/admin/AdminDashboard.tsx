'use client';

import React, { useState } from 'react';
import {
  Alert,
  Box,
  Card,
  CardContent,
  Chip,
  CircularProgress,
  FormControl,
  Grid,
  InputLabel,
  LinearProgress,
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
  Typography,
} from '@mui/material';
import { useQuery } from '@tanstack/react-query';
import { formatBrlFromCents, formatPtBrDate } from '@/components/portal/formatters';
import { apiClient, ApiClientError } from '@/lib/api/client';
import type { FinancialDashboardDto, StudentsDashboardDto } from '@/lib/api/types';
import { useI18n } from '@/lib/i18n';
import { queryKeys } from '@/lib/query/queryKeys';

const MONTHS = Array.from({ length: 12 }, (_, idx) => idx + 1);

export function AdminDashboard() {
  const { t, translateApiError } = useI18n();
  const now = new Date();
  const [year, setYear] = useState<number>(now.getFullYear());
  const [month, setMonth] = useState<number>(now.getMonth() + 1);

  const years = [now.getFullYear() - 1, now.getFullYear(), now.getFullYear() + 1];

  const {
    data: financial,
    isLoading: isLoadingFinancial,
    error: financialError,
  } = useQuery<FinancialDashboardDto>({
    queryKey: queryKeys.financialDashboard(year, month),
    queryFn: () =>
      apiClient.get<FinancialDashboardDto>(
        `/api/dashboard/financial?year=${year}&month=${month}`
      ),
  });

  const {
    data: students,
    isLoading: isLoadingStudents,
    error: studentsError,
  } = useQuery<StudentsDashboardDto>({
    queryKey: queryKeys.studentsDashboard,
    queryFn: () => apiClient.get<StudentsDashboardDto>('/api/dashboard/students'),
  });

  const isLoading = isLoadingFinancial || isLoadingStudents;
  const err = financialError ?? studentsError;
  const errorMessage = err
    ? err instanceof ApiClientError
      ? translateApiError(err.errorCode, err.apiMessage)
      : t('errors.UNKNOWN_ERROR')
    : null;

  const totalByModality = (students?.byModality ?? []).reduce(
    (sum, item) => sum + item.studentCount,
    0
  );

  return (
    <Box sx={{ maxWidth: 1280, mx: 'auto' }}>
      <Stack
        direction={{ xs: 'column', sm: 'row' }}
        justifyContent="space-between"
        alignItems={{ xs: 'flex-start', sm: 'center' }}
        spacing={2}
        sx={{ mb: 3 }}
      >
        <Box>
          <Typography variant="h4">{t('admin.title')}</Typography>
          <Typography variant="body2" color="text.secondary">
            {t('admin.subtitle')}
          </Typography>
        </Box>

        <Stack direction="row" spacing={1.5}>
          <FormControl size="small" sx={{ minWidth: 110 }}>
            <InputLabel id="dashboard-month-label">{t('admin.dashboard.monthLabel')}</InputLabel>
            <Select
              labelId="dashboard-month-label"
              label={t('admin.dashboard.monthLabel')}
              value={month}
              onChange={(e) => setMonth(Number(e.target.value))}
            >
              {MONTHS.map((m) => (
                <MenuItem key={m} value={m}>
                  {String(m).padStart(2, '0')}
                </MenuItem>
              ))}
            </Select>
          </FormControl>

          <FormControl size="small" sx={{ minWidth: 110 }}>
            <InputLabel id="dashboard-year-label">{t('admin.dashboard.yearLabel')}</InputLabel>
            <Select
              labelId="dashboard-year-label"
              label={t('admin.dashboard.yearLabel')}
              value={year}
              onChange={(e) => setYear(Number(e.target.value))}
            >
              {years.map((y) => (
                <MenuItem key={y} value={y}>
                  {y}
                </MenuItem>
              ))}
            </Select>
          </FormControl>
        </Stack>
      </Stack>

      {isLoading && (
        <Box sx={{ display: 'flex', justifyContent: 'center', py: 6 }}>
          <CircularProgress />
        </Box>
      )}

      {!isLoading && errorMessage && (
        <Alert severity="error" sx={{ mb: 3 }}>
          {errorMessage}
        </Alert>
      )}

      {!isLoading && financial && (
        <Stack spacing={3} sx={{ mb: 4 }}>
          <Typography variant="h6">{t('admin.financialSummary')}</Typography>

          <Grid container spacing={2}>
            <Grid size={{ xs: 12, md: 4 }}>
              <Card variant="outlined">
                <CardContent>
                  <Typography variant="caption" color="text.secondary">
                    {t('admin.dashboard.expectedRevenue')}
                  </Typography>
                  <Typography variant="h5" fontWeight={700} sx={{ mt: 0.5 }}>
                    {formatBrlFromCents(financial.expectedRevenueCents)}
                  </Typography>
                </CardContent>
              </Card>
            </Grid>
            <Grid size={{ xs: 12, md: 4 }}>
              <Card variant="outlined">
                <CardContent>
                  <Typography variant="caption" color="text.secondary">
                    {t('admin.dashboard.receivedRevenue')}
                  </Typography>
                  <Typography variant="h5" fontWeight={700} color="success.main" sx={{ mt: 0.5 }}>
                    {formatBrlFromCents(financial.receivedRevenueCents)}
                  </Typography>
                </CardContent>
              </Card>
            </Grid>
            <Grid size={{ xs: 12, md: 4 }}>
              <Card variant="outlined">
                <CardContent>
                  <Typography variant="caption" color="text.secondary">
                    {t('admin.dashboard.overdueAmount')}
                  </Typography>
                  <Typography variant="h5" fontWeight={700} color="error.main" sx={{ mt: 0.5 }}>
                    {formatBrlFromCents(financial.overdueAmountCents)}
                  </Typography>
                  <Typography variant="caption" color="text.secondary">
                    {t('admin.dashboard.overdueStudentsCount', {
                      count: financial.overdueStudentsCount,
                    })}
                  </Typography>
                </CardContent>
              </Card>
            </Grid>
          </Grid>

          <Grid container spacing={2}>
            <Grid size={{ xs: 12, md: 6 }}>
              <Paper variant="outlined" sx={{ p: 2 }}>
                <Typography variant="subtitle1" fontWeight={700} sx={{ mb: 1.5 }}>
                  {t('admin.dashboard.upcomingDueTitle')}
                </Typography>
                {financial.upcomingDueInvoices.length === 0 ? (
                  <Alert severity="info">{t('admin.dashboard.noUpcoming')}</Alert>
                ) : (
                  <TableContainer>
                    <Table size="small">
                      <TableHead>
                        <TableRow>
                          <TableCell>{t('admin.dashboard.colStudent')}</TableCell>
                          <TableCell>{t('admin.dashboard.colDueDate')}</TableCell>
                          <TableCell align="right">{t('admin.dashboard.colAmount')}</TableCell>
                        </TableRow>
                      </TableHead>
                      <TableBody>
                        {financial.upcomingDueInvoices.map((inv) => (
                          <TableRow key={inv.invoiceId}>
                            <TableCell>{inv.studentName}</TableCell>
                            <TableCell>{formatPtBrDate(inv.dueDate)}</TableCell>
                            <TableCell align="right">
                              {formatBrlFromCents(inv.amountCents)}
                            </TableCell>
                          </TableRow>
                        ))}
                      </TableBody>
                    </Table>
                  </TableContainer>
                )}
              </Paper>
            </Grid>

            <Grid size={{ xs: 12, md: 6 }}>
              <Paper variant="outlined" sx={{ p: 2 }}>
                <Typography variant="subtitle1" fontWeight={700} sx={{ mb: 1.5 }}>
                  {t('admin.dashboard.overdueTableTitle')}
                </Typography>
                {financial.overdueInvoices.length === 0 ? (
                  <Alert severity="success">{t('admin.dashboard.noOverdue')}</Alert>
                ) : (
                  <TableContainer>
                    <Table size="small">
                      <TableHead>
                        <TableRow>
                          <TableCell>{t('admin.dashboard.colStudent')}</TableCell>
                          <TableCell>{t('admin.dashboard.colDueDate')}</TableCell>
                          <TableCell align="right">{t('admin.dashboard.colAmount')}</TableCell>
                        </TableRow>
                      </TableHead>
                      <TableBody>
                        {financial.overdueInvoices.map((inv) => (
                          <TableRow key={inv.invoiceId}>
                            <TableCell>{inv.studentName}</TableCell>
                            <TableCell>{formatPtBrDate(inv.dueDate)}</TableCell>
                            <TableCell align="right">
                              <Chip
                                size="small"
                                color="error"
                                label={formatBrlFromCents(inv.amountCents)}
                              />
                            </TableCell>
                          </TableRow>
                        ))}
                      </TableBody>
                    </Table>
                  </TableContainer>
                )}
              </Paper>
            </Grid>
          </Grid>
        </Stack>
      )}

      {!isLoading && students && (
        <Stack spacing={3}>
          <Typography variant="h6">{t('admin.studentsSummary')}</Typography>

          <Grid container spacing={2}>
            {[
              { label: t('admin.dashboard.activeStudents'), value: students.activeStudentsCount },
              { label: t('admin.dashboard.pausedStudents'), value: students.pausedStudentsCount },
              {
                label: t('admin.dashboard.inactiveStudents'),
                value: students.inactiveStudentsCount,
              },
              {
                label: t('admin.dashboard.pendingMedCert'),
                value: students.pendingMedicalCertificateCount,
              },
              {
                label: t('admin.dashboard.withComorbidities'),
                value: students.studentsWithComorbiditiesCount,
              },
            ].map((kpi) => (
              <Grid key={kpi.label} size={{ xs: 6, sm: 4, md: 2.4 }}>
                <Card variant="outlined">
                  <CardContent>
                    <Typography variant="caption" color="text.secondary">
                      {kpi.label}
                    </Typography>
                    <Typography variant="h5" fontWeight={700} sx={{ mt: 0.5 }}>
                      {kpi.value}
                    </Typography>
                  </CardContent>
                </Card>
              </Grid>
            ))}
          </Grid>

          <Paper variant="outlined" sx={{ p: 2.5 }}>
            <Typography variant="subtitle1" fontWeight={700} sx={{ mb: 2 }}>
              {t('admin.dashboard.byModalityTitle')}
            </Typography>

            {students.byModality.length === 0 ? (
              <Alert severity="info">{t('admin.dashboard.noModalitiesData')}</Alert>
            ) : (
              <Stack spacing={1.5}>
                {students.byModality.map((item) => {
                  const pct =
                    totalByModality > 0
                      ? Math.round((item.studentCount / totalByModality) * 100)
                      : 0;
                  return (
                    <Box key={item.modalityName}>
                      <Stack direction="row" justifyContent="space-between" sx={{ mb: 0.5 }}>
                        <Typography variant="body2" fontWeight={600}>
                          {item.modalityName}
                        </Typography>
                        <Typography variant="body2" color="text.secondary">
                          {item.studentCount} ({pct}%)
                        </Typography>
                      </Stack>
                      <LinearProgress variant="determinate" value={pct} sx={{ height: 8, borderRadius: 4 }} />
                    </Box>
                  );
                })}
              </Stack>
            )}
          </Paper>
        </Stack>
      )}
    </Box>
  );
}
