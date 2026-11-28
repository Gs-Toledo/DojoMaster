'use client';

import React, { useState } from 'react';
import {
  Alert,
  Box,
  Button,
  Checkbox,
  Chip,
  CircularProgress,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  FormControlLabel,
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
import AddIcon from '@mui/icons-material/Add';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { apiClient, ApiClientError } from '@/lib/api/client';
import type {
  CreateTeacherRequest,
  ModalityDto,
  TeacherDto,
  UpdateTeacherRequest,
} from '@/lib/api/types';
import { useI18n } from '@/lib/i18n';
import { queryKeys } from '@/lib/query/queryKeys';

export function AdminTeachers() {
  const { t, translateApiError } = useI18n();
  const queryClient = useQueryClient();

  const [dialogOpen, setDialogOpen] = useState(false);
  const [editing, setEditing] = useState<TeacherDto | null>(null);
  const [fullName, setFullName] = useState('');
  const [email, setEmail] = useState('');
  const [cpf, setCpf] = useState('');
  const [phoneWhatsapp, setPhoneWhatsapp] = useState('');
  const [password, setPassword] = useState('');
  const [isActive, setIsActive] = useState(true);
  const [modalityIds, setModalityIds] = useState<string[]>([]);
  const [isSaving, setIsSaving] = useState(false);
  const [snackbar, setSnackbar] = useState<{
    open: boolean;
    message: string;
    severity: 'success' | 'error';
  }>({ open: false, message: '', severity: 'success' });

  const { data: teachers = [], isLoading } = useQuery<TeacherDto[]>({
    queryKey: queryKeys.adminTeachers,
    queryFn: () => apiClient.get<TeacherDto[]>('/api/teachers'),
  });

  const { data: modalities = [] } = useQuery<ModalityDto[]>({
    queryKey: queryKeys.adminModalities,
    queryFn: () => apiClient.get<ModalityDto[]>('/api/modalities'),
  });

  const openCreate = () => {
    setEditing(null);
    setFullName('');
    setEmail('');
    setCpf('');
    setPhoneWhatsapp('');
    setPassword('');
    setIsActive(true);
    setModalityIds([]);
    setDialogOpen(true);
  };

  const openEdit = (teacher: TeacherDto) => {
    setEditing(teacher);
    setFullName(teacher.fullName);
    setEmail(teacher.email);
    setCpf('');
    setPhoneWhatsapp(teacher.phoneWhatsapp ?? '');
    setPassword('');
    setIsActive(teacher.isActive);
    setModalityIds(teacher.modalities.map((m) => m.id));
    setDialogOpen(true);
  };

  const handleSubmit = async (event: React.FormEvent) => {
    event.preventDefault();
    setIsSaving(true);
    try {
      if (editing) {
        const payload: UpdateTeacherRequest = {
          fullName: fullName.trim(),
          isActive,
          phoneWhatsapp: phoneWhatsapp.trim() || null,
          modalityIds,
        };
        await apiClient.put(`/api/teachers/${editing.id}`, payload);
      } else {
        const payload: CreateTeacherRequest = {
          fullName: fullName.trim(),
          email: email.trim(),
          cpf: cpf.trim() || null,
          phoneWhatsapp: phoneWhatsapp.trim() || null,
          password,
          modalityIds,
        };
        await apiClient.post('/api/teachers', payload);
      }

      setDialogOpen(false);
      await queryClient.invalidateQueries({ queryKey: queryKeys.adminTeachers });
      setSnackbar({ open: true, message: t('admin.teachers.saved'), severity: 'success' });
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
    <Box sx={{ maxWidth: 1100, mx: 'auto' }}>
      <Stack direction="row" justifyContent="space-between" alignItems="center" sx={{ mb: 3 }}>
        <Typography variant="h4">{t('admin.teachers.title')}</Typography>
        <Button variant="contained" startIcon={<AddIcon />} onClick={openCreate}>
          {t('admin.teachers.addTeacher')}
        </Button>
      </Stack>

      {isLoading ? (
        <CircularProgress />
      ) : teachers.length === 0 ? (
        <Alert severity="info">{t('admin.teachers.empty')}</Alert>
      ) : (
        <TableContainer component={Paper} variant="outlined">
          <Table size="small">
            <TableHead>
              <TableRow>
                <TableCell>{t('admin.teachers.colName')}</TableCell>
                <TableCell>{t('admin.teachers.colContact')}</TableCell>
                <TableCell>{t('admin.teachers.colModalities')}</TableCell>
                <TableCell>{t('admin.teachers.colStatus')}</TableCell>
                <TableCell align="right">{t('admin.teachers.colActions')}</TableCell>
              </TableRow>
            </TableHead>
            <TableBody>
              {teachers.map((teacher) => (
                <TableRow key={teacher.id} hover>
                  <TableCell>{teacher.fullName}</TableCell>
                  <TableCell>
                    {teacher.email}
                    {teacher.phoneWhatsapp ? ` · ${teacher.phoneWhatsapp}` : ''}
                  </TableCell>
                  <TableCell>
                    <Stack direction="row" spacing={0.5} flexWrap="wrap" useFlexGap>
                      {teacher.modalities.map((m) => (
                        <Chip key={m.id} label={m.name} size="small" variant="outlined" />
                      ))}
                    </Stack>
                  </TableCell>
                  <TableCell>
                    <Chip
                      size="small"
                      color={teacher.isActive ? 'success' : 'default'}
                      label={teacher.isActive ? t('common.status.active') : t('common.status.inactive')}
                    />
                  </TableCell>
                  <TableCell align="right">
                    <Button size="small" variant="outlined" onClick={() => openEdit(teacher)}>
                      {t('common.edit')}
                    </Button>
                  </TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </TableContainer>
      )}

      <Dialog open={dialogOpen} onClose={() => !isSaving && setDialogOpen(false)} fullWidth maxWidth="xs">
        <form onSubmit={handleSubmit}>
          <DialogTitle>
            {editing ? t('admin.teachers.editTeacher') : t('admin.teachers.addTeacher')}
          </DialogTitle>
          <DialogContent>
            <Stack spacing={2} sx={{ mt: 1 }}>
              <TextField
                label={t('admin.teachers.fullName')}
                value={fullName}
                onChange={(e) => setFullName(e.target.value)}
                required
                fullWidth
              />
              {!editing && (
                <>
                  <TextField
                    label={t('admin.teachers.email')}
                    type="email"
                    value={email}
                    onChange={(e) => setEmail(e.target.value)}
                    required
                    fullWidth
                  />
                  <TextField
                    label={t('admin.teachers.cpf')}
                    value={cpf}
                    onChange={(e) => setCpf(e.target.value)}
                    fullWidth
                  />
                  <TextField
                    label={t('admin.teachers.password')}
                    type="password"
                    value={password}
                    onChange={(e) => setPassword(e.target.value)}
                    required
                    fullWidth
                  />
                </>
              )}
              <TextField
                label={t('admin.teachers.phoneWhatsapp')}
                value={phoneWhatsapp}
                onChange={(e) => setPhoneWhatsapp(e.target.value)}
                fullWidth
              />
              {editing && (
                <FormControlLabel
                  control={
                    <Switch checked={isActive} onChange={(e) => setIsActive(e.target.checked)} />
                  }
                  label={t('admin.teachers.activeLabel')}
                />
              )}
              <Box>
                <Typography variant="caption" color="text.secondary" display="block">
                  {t('admin.teachers.modalities')}
                </Typography>
                {modalities.map((mod) => (
                  <FormControlLabel
                    key={mod.id}
                    control={
                      <Checkbox
                        checked={modalityIds.includes(mod.id)}
                        onChange={(e) => {
                          const nextIds = e.target.checked
                            ? [...modalityIds, mod.id]
                            : modalityIds.filter((id) => id !== mod.id);
                          setModalityIds(nextIds);
                        }}
                      />
                    }
                    label={mod.name}
                  />
                ))}
              </Box>
            </Stack>
          </DialogContent>
          <DialogActions>
            <Button onClick={() => setDialogOpen(false)} disabled={isSaving}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" variant="contained" disabled={isSaving}>
              {t('common.save')}
            </Button>
          </DialogActions>
        </form>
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
