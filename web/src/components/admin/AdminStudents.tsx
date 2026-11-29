'use client';

import React, { useState } from 'react';
import {
  Alert,
  Box,
  Button,
  Checkbox,
  Chip,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  FormControl,
  FormControlLabel,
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
  TextField,
  Typography,
} from '@mui/material';
import PictureAsPdfIcon from '@mui/icons-material/PictureAsPdf';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { StudentAvatar } from '@/components/StudentAvatar';
import { PageSkeleton } from '@/components/ui/PageSkeleton';
import {
  normalizeMedicalCertStatus,
  normalizeStudentStatus,
  sanitizeFilenameSegment,
  triggerBlobDownload,
} from '@/components/portal/formatters';
import { apiClient, ApiClientError } from '@/lib/api/client';
import type { StudentDetailDto, TeacherDto } from '@/lib/api/types';
import { useI18n } from '@/lib/i18n';
import { queryKeys } from '@/lib/query/queryKeys';

export function AdminStudents() {
  const { t, translateApiError } = useI18n();
  const queryClient = useQueryClient();

  const [statusDialogStudent, setStatusDialogStudent] = useState<StudentDetailDto | null>(null);
  const [nextStatus, setNextStatus] = useState<'Active' | 'Paused' | 'Inactive'>('Active');

  const [teachersDialogStudent, setTeachersDialogStudent] = useState<StudentDetailDto | null>(null);
  const [selectedTeacherIds, setSelectedTeacherIds] = useState<string[]>([]);

  const [reviewDialogStudent, setReviewDialogStudent] = useState<StudentDetailDto | null>(null);
  const [reviewDecision, setReviewDecision] = useState<'Approved' | 'Rejected'>('Approved');
  const [reviewValidUntil, setReviewValidUntil] = useState('');

  const [isBusy, setIsBusy] = useState(false);
  const [snackbar, setSnackbar] = useState<{
    open: boolean;
    message: string;
    severity: 'success' | 'error';
  }>({ open: false, message: '', severity: 'success' });

  const { data: students = [], isLoading } = useQuery<StudentDetailDto[]>({
    queryKey: queryKeys.adminStudents,
    queryFn: () => apiClient.get<StudentDetailDto[]>('/api/students'),
  });

  const { data: teachers = [] } = useQuery<TeacherDto[]>({
    queryKey: queryKeys.adminTeachers,
    queryFn: () => apiClient.get<TeacherDto[]>('/api/teachers'),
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

  const refreshStudents = async () => {
    await queryClient.invalidateQueries({ queryKey: queryKeys.adminStudents });
  };

  const handleSaveStatus = async () => {
    if (!statusDialogStudent) return;
    setIsBusy(true);
    try {
      await apiClient.patch(`/api/students/${statusDialogStudent.id}/status`, {
        status: nextStatus,
      });
      setStatusDialogStudent(null);
      notify(t('admin.students.statusUpdated'));
      await refreshStudents();
    } catch (err) {
      handleError(err);
    } finally {
      setIsBusy(false);
    }
  };

  const handleSaveTeachers = async () => {
    if (!teachersDialogStudent) return;
    setIsBusy(true);
    try {
      await apiClient.put(`/api/students/${teachersDialogStudent.id}/teachers`, {
        teacherIds: selectedTeacherIds,
      });
      setTeachersDialogStudent(null);
      notify(t('admin.students.teachersUpdated'));
      await refreshStudents();
    } catch (err) {
      handleError(err);
    } finally {
      setIsBusy(false);
    }
  };

  const handleSaveReview = async () => {
    if (!reviewDialogStudent) return;
    setIsBusy(true);
    try {
      await apiClient.patch(`/api/students/${reviewDialogStudent.id}/medical-certificate/review`, {
        status: reviewDecision,
        validUntil: reviewValidUntil.trim() || null,
      });
      setReviewDialogStudent(null);
      notify(t('admin.students.reviewSaved'));
      await refreshStudents();
    } catch (err) {
      handleError(err);
    } finally {
      setIsBusy(false);
    }
  };

  const handleDownloadPdf = async (student: StudentDetailDto) => {
    try {
      const blob = await apiClient.getBlob(`/api/students/${student.id}/enrollment-pdf`);
      triggerBlobDownload(blob, `ficha-${sanitizeFilenameSegment(student.fullName)}.pdf`);
    } catch (err) {
      handleError(err);
    }
  };

  return (
    <Box sx={{ maxWidth: 1280, mx: 'auto' }}>
      <Typography variant="h4" sx={{ mb: 3 }}>
        {t('admin.students.title')}
      </Typography>

      {isLoading ? (
        <PageSkeleton />
      ) : students.length === 0 ? (
        <Alert severity="info">{t('admin.students.empty')}</Alert>
      ) : (
        <TableContainer component={Paper} variant="outlined">
          <Table size="small">
            <TableHead>
              <TableRow>
                <TableCell>{t('admin.students.colStudent')}</TableCell>
                <TableCell>{t('admin.students.colStatus')}</TableCell>
                <TableCell>{t('admin.students.colMedCert')}</TableCell>
                <TableCell>{t('admin.students.colComorbidities')}</TableCell>
                <TableCell>{t('admin.students.colTeachers')}</TableCell>
                <TableCell align="right">{t('admin.students.colActions')}</TableCell>
              </TableRow>
            </TableHead>
            <TableBody>
              {students.map((student) => {
                const status = normalizeStudentStatus(student.status);
                const medCert = normalizeMedicalCertStatus(student.medicalCertificateStatus);
                const activeFlags = (student.comorbidityFlags ?? []).filter((f) => f.isActive);
                const teacherNames =
                  student.teachers?.map((tc) => tc.fullName) ??
                  teachers
                    .filter((tc) => student.teacherIds.includes(tc.id))
                    .map((tc) => tc.fullName);

                return (
                  <TableRow key={student.id} hover>
                    <TableCell>
                      <Stack direction="row" spacing={1.5} alignItems="center">
                        <StudentAvatar
                          avatarUrl={student.avatarUrl}
                          resolvedAvatarUrl={student.resolvedAvatarUrl}
                          name={student.fullName}
                          size={34}
                        />
                        <Typography variant="body2" fontWeight={600}>
                          {student.fullName}
                        </Typography>
                      </Stack>
                    </TableCell>
                    <TableCell>
                      <Chip
                        size="small"
                        color={
                          status === 'Active'
                            ? 'success'
                            : status === 'Paused'
                              ? 'warning'
                              : 'default'
                        }
                        label={t(`common.status.${status.toLowerCase()}`)}
                      />
                    </TableCell>
                    <TableCell>
                      <Chip
                        size="small"
                        color={
                          medCert === 'Approved'
                            ? 'success'
                            : medCert === 'PendingReview'
                              ? 'warning'
                              : medCert === 'PendingUpload' || medCert === 'Rejected'
                                ? 'error'
                                : 'default'
                        }
                        label={t(`portal.health.medicalCertStatus.${medCert}`)}
                      />
                    </TableCell>
                    <TableCell>
                      {activeFlags.length > 0 ? (
                        <Chip size="small" color="error" label={`${activeFlags.length}`} />
                      ) : (
                        '—'
                      )}
                    </TableCell>
                    <TableCell>
                      {teacherNames.length > 0 ? teacherNames.join(', ') : '—'}
                    </TableCell>
                    <TableCell align="right">
                      <Stack direction="row" spacing={0.75} justifyContent="flex-end" flexWrap="wrap">
                        <Button
                          size="small"
                          variant="outlined"
                          onClick={() => {
                            setStatusDialogStudent(student);
                            setNextStatus(
                              status === 'Active' || status === 'Paused' || status === 'Inactive'
                                ? status
                                : 'Active'
                            );
                          }}
                        >
                          {t('admin.students.changeStatus')}
                        </Button>
                        <Button
                          size="small"
                          variant="outlined"
                          onClick={() => {
                            setTeachersDialogStudent(student);
                            setSelectedTeacherIds(student.teacherIds ?? []);
                          }}
                        >
                          {t('admin.students.assignTeachers')}
                        </Button>
                        {medCert === 'PendingReview' && (
                          <Button
                            size="small"
                            variant="contained"
                            color="warning"
                            onClick={() => {
                              setReviewDialogStudent(student);
                              setReviewDecision('Approved');
                              setReviewValidUntil('');
                            }}
                          >
                            {t('admin.students.reviewMedCert')}
                          </Button>
                        )}
                        <Button
                          size="small"
                          startIcon={<PictureAsPdfIcon />}
                          onClick={() => handleDownloadPdf(student)}
                        >
                          {t('admin.students.downloadPdf')}
                        </Button>
                      </Stack>
                    </TableCell>
                  </TableRow>
                );
              })}
            </TableBody>
          </Table>
        </TableContainer>
      )}

      <Dialog
        open={Boolean(statusDialogStudent)}
        onClose={() => !isBusy && setStatusDialogStudent(null)}
        fullWidth
        maxWidth="xs"
      >
        <DialogTitle>{t('admin.students.statusDialogTitle')}</DialogTitle>
        <DialogContent>
          <Stack spacing={2} sx={{ mt: 1 }}>
            <Alert severity="warning">{t('admin.students.statusCancelNotice')}</Alert>
            <FormControl fullWidth>
              <InputLabel id="student-status-label">{t('admin.students.colStatus')}</InputLabel>
              <Select
                labelId="student-status-label"
                label={t('admin.students.colStatus')}
                value={nextStatus}
                onChange={(e) =>
                  setNextStatus(e.target.value as 'Active' | 'Paused' | 'Inactive')
                }
              >
                <MenuItem value="Active">{t('common.status.active')}</MenuItem>
                <MenuItem value="Paused">{t('common.status.paused')}</MenuItem>
                <MenuItem value="Inactive">{t('common.status.inactive')}</MenuItem>
              </Select>
            </FormControl>
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setStatusDialogStudent(null)} disabled={isBusy}>
            {t('common.cancel')}
          </Button>
          <Button variant="contained" onClick={handleSaveStatus} disabled={isBusy}>
            {t('common.save')}
          </Button>
        </DialogActions>
      </Dialog>

      <Dialog
        open={Boolean(teachersDialogStudent)}
        onClose={() => !isBusy && setTeachersDialogStudent(null)}
        fullWidth
        maxWidth="xs"
      >
        <DialogTitle>{t('admin.students.teachersDialogTitle')}</DialogTitle>
        <DialogContent>
          <Stack sx={{ mt: 1 }}>
            {teachers.map((teacher) => (
              <FormControlLabel
                key={teacher.id}
                control={
                  <Checkbox
                    checked={selectedTeacherIds.includes(teacher.id)}
                    onChange={(e) => {
                      const checked = e.target.checked;
                      const nextIds = checked
                        ? [...selectedTeacherIds, teacher.id]
                        : selectedTeacherIds.filter((id) => id !== teacher.id);
                      setSelectedTeacherIds(nextIds);
                    }}
                  />
                }
                label={teacher.fullName}
              />
            ))}
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setTeachersDialogStudent(null)} disabled={isBusy}>
            {t('common.cancel')}
          </Button>
          <Button variant="contained" onClick={handleSaveTeachers} disabled={isBusy}>
            {t('common.save')}
          </Button>
        </DialogActions>
      </Dialog>

      <Dialog
        open={Boolean(reviewDialogStudent)}
        onClose={() => !isBusy && setReviewDialogStudent(null)}
        fullWidth
        maxWidth="xs"
      >
        <DialogTitle>{t('admin.students.reviewDialogTitle')}</DialogTitle>
        <DialogContent>
          <Stack spacing={2} sx={{ mt: 1 }}>
            <FormControl fullWidth>
              <InputLabel id="review-decision-label">
                {t('admin.students.reviewDecisionLabel')}
              </InputLabel>
              <Select
                labelId="review-decision-label"
                label={t('admin.students.reviewDecisionLabel')}
                value={reviewDecision}
                onChange={(e) =>
                  setReviewDecision(e.target.value as 'Approved' | 'Rejected')
                }
              >
                <MenuItem value="Approved">{t('admin.students.reviewApproved')}</MenuItem>
                <MenuItem value="Rejected">{t('admin.students.reviewRejected')}</MenuItem>
              </Select>
            </FormControl>
            <TextField
              type="date"
              label={t('admin.students.reviewValidUntilLabel')}
              value={reviewValidUntil}
              onChange={(e) => setReviewValidUntil(e.target.value)}
              slotProps={{ inputLabel: { shrink: true } }}
              fullWidth
            />
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setReviewDialogStudent(null)} disabled={isBusy}>
            {t('common.cancel')}
          </Button>
          <Button variant="contained" onClick={handleSaveReview} disabled={isBusy}>
            {t('common.save')}
          </Button>
        </DialogActions>
      </Dialog>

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
