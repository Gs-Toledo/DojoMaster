'use client';

import React, { useMemo, useState } from 'react';
import {
  Alert,
  Box,
  Button,
  Chip,
  CircularProgress,
  FormControl,
  InputLabel,
  MenuItem,
  Paper,
  Select,
  Snackbar,
  Stack,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TableRow,
  Typography,
} from '@mui/material';
import MedicalServicesIcon from '@mui/icons-material/MedicalServices';
import WarningAmberIcon from '@mui/icons-material/WarningAmber';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { StudentAvatar } from '@/components/StudentAvatar';
import { normalizeMedicalCertStatus } from '@/components/portal/formatters';
import { apiClient, ApiClientError } from '@/lib/api/client';
import type { StudentDetailDto } from '@/lib/api/types';
import { useI18n } from '@/lib/i18n';
import { queryKeys } from '@/lib/query/queryKeys';
import { getComorbiditySeverityColor, StudentDetailDrawer } from './StudentDetailDrawer';

type FinancialFilter = 'All' | 'UpToDate' | 'Overdue';

export function TeacherPanel() {
  const { t, translateApiError } = useI18n();
  const queryClient = useQueryClient();

  const [hasComorbidity, setHasComorbidity] = useState(false);
  const [medicalCertPending, setMedicalCertPending] = useState(false);
  const [financialStatus, setFinancialStatus] = useState<FinancialFilter>('All');
  const [selectedStudentId, setSelectedStudentId] = useState<string | null>(null);
  const [snackbar, setSnackbar] = useState<{
    open: boolean;
    message: string;
    severity: 'success' | 'error' | 'info' | 'warning';
  }>({ open: false, message: '', severity: 'info' });

  const queryPath = useMemo(() => {
    const params = new URLSearchParams();
    if (hasComorbidity) {
      params.set('hasComorbidity', 'true');
    }
    if (medicalCertPending) {
      params.set('medicalCertPending', 'true');
    }
    if (financialStatus !== 'All') {
      params.set('financialStatus', financialStatus);
    }
    const qs = params.toString();
    return qs ? `/api/teacher/students?${qs}` : '/api/teacher/students';
  }, [hasComorbidity, medicalCertPending, financialStatus]);

  const {
    data: students = [],
    isLoading,
    error,
  } = useQuery<StudentDetailDto[]>({
    queryKey: queryKeys.teacherStudents({
      hasComorbidity: hasComorbidity || undefined,
      medicalCertPending: medicalCertPending || undefined,
      financialStatus: financialStatus === 'All' ? undefined : financialStatus,
    }),
    queryFn: () => apiClient.get<StudentDetailDto[]>(queryPath),
  });

  const handleNotify = (
    message: string,
    severity: 'success' | 'error' | 'info' | 'warning' = 'info'
  ) => {
    setSnackbar({ open: true, message, severity });
  };

  const handleRefresh = async () => {
    await queryClient.invalidateQueries({ queryKey: ['teacherStudents'] });
  };

  const errorMessage = error
    ? error instanceof ApiClientError
      ? translateApiError(error.errorCode, error.apiMessage)
      : t('errors.UNKNOWN_ERROR')
    : null;

  return (
    <Box sx={{ maxWidth: 1200, mx: 'auto' }}>
      <Stack spacing={0.5} sx={{ mb: 3 }}>
        <Typography variant="h4">{t('teacher.title')}</Typography>
        <Typography variant="body2" color="text.secondary">
          {t('teacher.subtitle')}
        </Typography>
      </Stack>

      <Paper variant="outlined" sx={{ p: 2, mb: 3 }}>
        <Stack
          direction={{ xs: 'column', sm: 'row' }}
          spacing={2}
          alignItems={{ xs: 'stretch', sm: 'center' }}
          flexWrap="wrap"
          useFlexGap
        >
          <Chip
            clickable
            icon={<WarningAmberIcon />}
            label={t('teacher.filters.withComorbidity')}
            color={hasComorbidity ? 'error' : 'default'}
            variant={hasComorbidity ? 'filled' : 'outlined'}
            aria-pressed={hasComorbidity}
            onClick={() => setHasComorbidity((prev) => !prev)}
          />

          <Chip
            clickable
            icon={<MedicalServicesIcon />}
            label={t('teacher.filters.medicalCertPending')}
            color={medicalCertPending ? 'warning' : 'default'}
            variant={medicalCertPending ? 'filled' : 'outlined'}
            aria-pressed={medicalCertPending}
            onClick={() => setMedicalCertPending((prev) => !prev)}
          />

          <FormControl size="small" sx={{ minWidth: 180 }}>
            <InputLabel id="teacher-financial-filter-label">
              {t('teacher.filters.financialLabel')}
            </InputLabel>
            <Select
              labelId="teacher-financial-filter-label"
              label={t('teacher.filters.financialLabel')}
              value={financialStatus}
              onChange={(e) => setFinancialStatus(e.target.value as FinancialFilter)}
            >
              <MenuItem value="All">{t('teacher.filters.financialAll')}</MenuItem>
              <MenuItem value="UpToDate">{t('teacher.filters.financialUpToDate')}</MenuItem>
              <MenuItem value="Overdue">{t('teacher.filters.financialOverdue')}</MenuItem>
            </Select>
          </FormControl>
        </Stack>
      </Paper>

      {isLoading && (
        <Stack direction="row" spacing={1.5} alignItems="center" sx={{ py: 4 }}>
          <CircularProgress size={24} />
          <Typography variant="body2">{t('teacher.loadingStudents')}</Typography>
        </Stack>
      )}

      {!isLoading && errorMessage && (
        <Alert severity="error" sx={{ mb: 2 }}>
          {errorMessage}
        </Alert>
      )}

      {!isLoading && !errorMessage && students.length === 0 && (
        <Alert severity="info">{t('teacher.emptyStudents')}</Alert>
      )}

      {!isLoading && !errorMessage && students.length > 0 && (
        <TableContainer component={Paper} variant="outlined">
          <Table>
            <TableHead>
              <TableRow>
                <TableCell>{t('teacher.table.student')}</TableCell>
                <TableCell>{t('teacher.table.modalities')}</TableCell>
                <TableCell>{t('teacher.table.health')}</TableCell>
                <TableCell>{t('teacher.table.medicalCert')}</TableCell>
                <TableCell>{t('teacher.table.financial')}</TableCell>
                <TableCell align="right">{t('teacher.table.actions')}</TableCell>
              </TableRow>
            </TableHead>
            <TableBody>
              {students.map((student) => {
                const activeComorbidities = (student.comorbidityFlags ?? []).filter(
                  (c) => c.isActive
                );
                const highestSeverity = activeComorbidities.some((c) => c.severity === 'Critical')
                  ? 'Critical'
                  : activeComorbidities.some((c) => c.severity === 'Attention')
                    ? 'Attention'
                    : activeComorbidities[0]?.severity;

                const medCertStatus = normalizeMedicalCertStatus(student.medicalCertificateStatus);
                const overdueCount =
                  student.financialSummary?.overdueInvoicesCount ??
                  student.overdueInvoicesCount ??
                  0;
                const openCount =
                  student.financialSummary?.openInvoicesCount ?? student.openInvoicesCount ?? 0;

                return (
                  <TableRow key={student.id} hover>
                    <TableCell>
                      <Stack direction="row" spacing={1.5} alignItems="center">
                        <StudentAvatar
                          avatarUrl={student.avatarUrl}
                          resolvedAvatarUrl={student.resolvedAvatarUrl}
                          name={student.fullName}
                          size={36}
                        />
                        <Typography variant="body2" fontWeight={600}>
                          {student.fullName}
                        </Typography>
                      </Stack>
                    </TableCell>
                    <TableCell>
                      <Stack direction="row" spacing={0.5} flexWrap="wrap" useFlexGap>
                        {(student.modalities ?? []).map((m) => (
                          <Chip key={m.id} label={m.name} size="small" variant="outlined" />
                        ))}
                      </Stack>
                    </TableCell>
                    <TableCell>
                      {activeComorbidities.length > 0 ? (
                        <Stack direction="row" spacing={0.5} flexWrap="wrap" useFlexGap>
                          {activeComorbidities.map((flag) => (
                            <Chip
                              key={flag.id}
                              size="small"
                              icon={<WarningAmberIcon />}
                              color={getComorbiditySeverityColor(flag.severity)}
                              label={flag.title}
                            />
                          ))}
                        </Stack>
                      ) : (
                        <Typography variant="caption" color="text.secondary">
                          {t('teacher.table.noComorbidity')}
                        </Typography>
                      )}
                      {highestSeverity === 'Critical' && (
                        <Typography
                          variant="caption"
                          color="error"
                          display="block"
                          fontWeight={700}
                        >
                          {t('teacher.comorbidityAlert')}
                        </Typography>
                      )}
                    </TableCell>
                    <TableCell>
                      <Chip
                        size="small"
                        color={
                          medCertStatus === 'Approved'
                            ? 'success'
                            : medCertStatus === 'PendingUpload' || medCertStatus === 'Rejected'
                              ? 'error'
                              : medCertStatus === 'PendingReview'
                                ? 'warning'
                                : 'default'
                        }
                        label={t(`portal.health.medicalCertStatus.${medCertStatus}`)}
                      />
                    </TableCell>
                    <TableCell>
                      {overdueCount > 0 ? (
                        <Chip
                          size="small"
                          color="error"
                          label={t('teacher.table.overdueInvoicesCount', { count: overdueCount })}
                        />
                      ) : openCount > 0 ? (
                        <Chip
                          size="small"
                          color="warning"
                          label={t('teacher.table.openInvoicesCount', { count: openCount })}
                        />
                      ) : (
                        <Chip size="small" color="success" label={t('portal.upToDate')} />
                      )}
                    </TableCell>
                    <TableCell align="right">
                      <Button
                        size="small"
                        variant="outlined"
                        onClick={() => setSelectedStudentId(student.id)}
                      >
                        {t('teacher.table.viewDetails')}
                      </Button>
                    </TableCell>
                  </TableRow>
                );
              })}
            </TableBody>
          </Table>
        </TableContainer>
      )}

      <StudentDetailDrawer
        studentId={selectedStudentId}
        onClose={() => setSelectedStudentId(null)}
        onNotify={handleNotify}
        onChanged={handleRefresh}
      />

      <Snackbar
        open={snackbar.open}
        autoHideDuration={4000}
        onClose={() => setSnackbar((prev) => ({ ...prev, open: false }))}
        anchorOrigin={{ vertical: 'bottom', horizontal: 'center' }}
      >
        <Alert
          severity={snackbar.severity}
          variant="filled"
          onClose={() => setSnackbar((prev) => ({ ...prev, open: false }))}
        >
          {snackbar.message}
        </Alert>
      </Snackbar>
    </Box>
  );
}
