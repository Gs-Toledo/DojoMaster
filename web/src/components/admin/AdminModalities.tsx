'use client';

import React, { useState } from 'react';
import {
  Alert,
  Box,
  Button,
  Chip,
  CircularProgress,
  Paper,
  Snackbar,
  Stack,
  TextField,
  Typography,
} from '@mui/material';
import AddIcon from '@mui/icons-material/Add';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { apiClient, ApiClientError } from '@/lib/api/client';
import type { ModalityDto } from '@/lib/api/types';
import { useI18n } from '@/lib/i18n';
import { queryKeys } from '@/lib/query/queryKeys';

export function AdminModalities() {
  const { t, translateApiError } = useI18n();
  const queryClient = useQueryClient();
  const [name, setName] = useState('');
  const [isSaving, setIsSaving] = useState(false);
  const [snackbar, setSnackbar] = useState<{ open: boolean; message: string; severity: 'success' | 'error' }>({
    open: false,
    message: '',
    severity: 'success',
  });

  const { data: modalities = [], isLoading } = useQuery<ModalityDto[]>({
    queryKey: queryKeys.adminModalities,
    queryFn: () => apiClient.get<ModalityDto[]>('/api/modalities'),
  });

  const handleCreate = async (event: React.FormEvent) => {
    event.preventDefault();
    if (!name.trim()) return;
    setIsSaving(true);
    try {
      await apiClient.post<ModalityDto>('/api/modalities', { name: name.trim() });
      setName('');
      await queryClient.invalidateQueries({ queryKey: queryKeys.adminModalities });
      setSnackbar({ open: true, message: t('admin.modalities.created'), severity: 'success' });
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
    <Box sx={{ maxWidth: 900, mx: 'auto' }}>
      <Typography variant="h4" sx={{ mb: 3 }}>
        {t('admin.modalities.title')}
      </Typography>

      <Paper variant="outlined" sx={{ p: 2.5, mb: 3 }}>
        <form onSubmit={handleCreate}>
          <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
            <TextField
              label={t('admin.modalities.addLabel')}
              value={name}
              onChange={(e) => setName(e.target.value)}
              fullWidth
              size="small"
              required
            />
            <Button
              type="submit"
              variant="contained"
              startIcon={<AddIcon />}
              disabled={isSaving || !name.trim()}
              sx={{ whiteSpace: 'nowrap' }}
            >
              {t('admin.modalities.addButton')}
            </Button>
          </Stack>
        </form>
      </Paper>

      {isLoading ? (
        <CircularProgress />
      ) : modalities.length === 0 ? (
        <Alert severity="info">{t('admin.modalities.empty')}</Alert>
      ) : (
        <Paper variant="outlined" sx={{ p: 2.5 }}>
          <Stack direction="row" spacing={1} flexWrap="wrap" useFlexGap>
            {modalities.map((m) => (
              <Chip
                key={m.id}
                label={m.name}
                color={m.isActive ? 'primary' : 'default'}
                variant="outlined"
              />
            ))}
          </Stack>
        </Paper>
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
