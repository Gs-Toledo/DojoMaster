'use client';

import React, { useEffect, useState } from 'react';
import { useRouter } from 'next/navigation';
import DarkModeIcon from '@mui/icons-material/DarkMode';
import LightModeIcon from '@mui/icons-material/LightMode';
import SaveIcon from '@mui/icons-material/Save';
import Alert from '@mui/material/Alert';
import Avatar from '@mui/material/Avatar';
import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import Card from '@mui/material/Card';
import CardContent from '@mui/material/CardContent';
import CircularProgress from '@mui/material/CircularProgress';
import Divider from '@mui/material/Divider';
import Grid from '@mui/material/Grid';
import Stack from '@mui/material/Stack';
import TextField from '@mui/material/TextField';
import ToggleButton from '@mui/material/ToggleButton';
import ToggleButtonGroup from '@mui/material/ToggleButtonGroup';
import Typography from '@mui/material/Typography';
import { sanitizePassword } from '@dojomaster/shared/sanitizers';
import { AppShell } from '@/components/AppShell';
import { ConfirmDialog } from '@/components/ui/ConfirmDialog';
import { PageSkeleton } from '@/components/ui/PageSkeleton';
import { ApiClientError } from '@/lib/api/client';
import { useAuth } from '@/lib/auth/AuthContext';
import { useI18n } from '@/lib/i18n';
import { type ColorMode, useTenantTheme } from '@/lib/theme/TenantThemeProvider';

export default function ProfilePage() {
  const router = useRouter();
  const { user, isAuthenticated, isLoading, updateProfile } = useAuth();
  const { colorMode, setColorMode } = useTenantTheme();
  const { translateApiError } = useI18n();

  const [fullName, setFullName] = useState('');
  const [phoneWhatsapp, setPhoneWhatsapp] = useState('');
  const [avatarUrl, setAvatarUrl] = useState('');
  const [currentPassword, setCurrentPassword] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [confirmNewPassword, setConfirmNewPassword] = useState('');

  const [saving, setSaving] = useState(false);
  const [confirmOpen, setConfirmOpen] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [successMessage, setSuccessMessage] = useState<string | null>(null);

  useEffect(() => {
    if (!isLoading && !isAuthenticated) {
      router.replace('/login');
    }
  }, [isAuthenticated, isLoading, router]);

  useEffect(() => {
    if (user) {
      setFullName(user.fullName ?? '');
      setPhoneWhatsapp(user.phoneWhatsapp ?? '');
      setAvatarUrl(user.avatarUrl ?? '');
    }
  }, [user]);

  const handleRequestSave = (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setErrorMessage(null);
    setSuccessMessage(null);

    const cleanedNew = sanitizePassword(newPassword);
    const cleanedConfirm = sanitizePassword(confirmNewPassword);
    if (cleanedNew && cleanedNew !== cleanedConfirm) {
      setErrorMessage('A confirmação da nova senha não confere.');
      return;
    }

    setConfirmOpen(true);
  };

  const handleConfirmSave = async () => {
    setConfirmOpen(false);
    setSaving(true);
    setErrorMessage(null);
    setSuccessMessage(null);

    try {
      const cleanedCurrent = sanitizePassword(currentPassword);
      const cleanedNew = sanitizePassword(newPassword);

      await updateProfile({
        fullName: fullName.trim() || null,
        phoneWhatsapp: phoneWhatsapp.trim() || null,
        avatarUrl: avatarUrl.trim() || null,
        currentPassword: cleanedNew ? cleanedCurrent : null,
        newPassword: cleanedNew || null,
      });

      setCurrentPassword('');
      setNewPassword('');
      setConfirmNewPassword('');
      setSuccessMessage('Suas informações foram atualizadas com sucesso.');
    } catch (error) {
      if (error instanceof ApiClientError) {
        setErrorMessage(translateApiError(error.errorCode, error.apiMessage));
      } else {
        setErrorMessage(translateApiError('UNKNOWN_ERROR'));
      }
    } finally {
      setSaving(false);
    }
  };

  const handleModeChange = (_event: React.MouseEvent<HTMLElement>, next: ColorMode | null) => {
    if (next) {
      setColorMode(next);
    }
  };

  const displayName = fullName.trim() || user?.email || 'Usuário';

  if (isLoading || !isAuthenticated) {
    return <PageSkeleton />;
  }

  return (
    <AppShell>
        <Stack spacing={3}>
          <Box>
            <Typography variant="h4">Meu Perfil & Preferências</Typography>
            <Typography variant="body2" color="text.secondary">
              Atualize seus dados pessoais, altere sua senha e personalize a aparência da plataforma.
            </Typography>
          </Box>

          {errorMessage && <Alert severity="error">{errorMessage}</Alert>}
          {successMessage && <Alert severity="success">{successMessage}</Alert>}

          <Grid container spacing={3}>
            <Grid size={{ xs: 12, md: 8 }}>
              <Card>
                <CardContent>
                  <Box component="form" onSubmit={handleRequestSave} noValidate>
                    <Stack spacing={2.5}>
                      <Stack direction="row" spacing={2} alignItems="center">
                        <Avatar
                          src={avatarUrl.trim() || undefined}
                          sx={{ width: 56, height: 56, bgcolor: 'primary.main' }}
                        >
                          {displayName.slice(0, 1).toUpperCase()}
                        </Avatar>
                        <Box>
                          <Typography variant="h6">{displayName}</Typography>
                          <Typography variant="body2" color="text.secondary">
                            {user?.email}
                          </Typography>
                        </Box>
                      </Stack>

                      <Divider />

                      <TextField
                        label="Nome completo"
                        value={fullName}
                        onChange={(e) => setFullName(e.target.value)}
                        onBlur={() => setFullName((prev) => prev.trim())}
                        fullWidth
                      />

                      <TextField
                        label="WhatsApp / Telefone"
                        value={phoneWhatsapp}
                        onChange={(e) => setPhoneWhatsapp(e.target.value)}
                        onBlur={() => setPhoneWhatsapp((prev) => prev.trim())}
                        placeholder="5521999999999"
                        fullWidth
                      />

                      <TextField
                        label="URL da foto de perfil (avatar)"
                        value={avatarUrl}
                        onChange={(e) => setAvatarUrl(e.target.value)}
                        onBlur={() => setAvatarUrl((prev) => prev.trim())}
                        placeholder="https://..."
                        fullWidth
                      />

                      <Divider />

                      <Typography variant="subtitle1" fontWeight={600}>
                        Alterar senha (opcional)
                      </Typography>

                      <TextField
                        label="Senha atual"
                        type="password"
                        value={currentPassword}
                        onChange={(e) => setCurrentPassword(e.target.value)}
                        onBlur={() => setCurrentPassword((prev) => sanitizePassword(prev))}
                        autoComplete="current-password"
                        fullWidth
                      />

                      <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
                        <TextField
                          label="Nova senha"
                          type="password"
                          value={newPassword}
                          onChange={(e) => setNewPassword(e.target.value)}
                          onBlur={() => setNewPassword((prev) => sanitizePassword(prev))}
                          autoComplete="new-password"
                          fullWidth
                        />
                        <TextField
                          label="Confirmar nova senha"
                          type="password"
                          value={confirmNewPassword}
                          onChange={(e) => setConfirmNewPassword(e.target.value)}
                          onBlur={() => setConfirmNewPassword((prev) => sanitizePassword(prev))}
                          autoComplete="new-password"
                          fullWidth
                        />
                      </Stack>

                      <Box sx={{ display: 'flex', justifyContent: 'flex-end' }}>
                        <Button
                          type="submit"
                          variant="contained"
                          disabled={saving}
                          startIcon={
                            saving ? <CircularProgress size={18} color="inherit" /> : <SaveIcon />
                          }
                        >
                          {saving ? 'Salvando...' : 'Salvar alterações'}
                        </Button>
                      </Box>
                    </Stack>
                  </Box>
                </CardContent>
              </Card>
            </Grid>

            <Grid size={{ xs: 12, md: 4 }}>
              <Card>
                <CardContent>
                  <Stack spacing={2}>
                    <Typography variant="h6">Aparência</Typography>
                    <Typography variant="body2" color="text.secondary">
                      Escolha o tema de exibição da sua conta mantendo as cores da academia.
                    </Typography>
                    <ToggleButtonGroup
                      value={colorMode}
                      exclusive
                      onChange={handleModeChange}
                      fullWidth
                      aria-label="Modo de exibição"
                    >
                      <ToggleButton value="light">
                        <LightModeIcon sx={{ mr: 1 }} fontSize="small" />
                        Claro
                      </ToggleButton>
                      <ToggleButton value="dark">
                        <DarkModeIcon sx={{ mr: 1 }} fontSize="small" />
                        Escuro
                      </ToggleButton>
                    </ToggleButtonGroup>
                  </Stack>
                </CardContent>
              </Card>
            </Grid>
          </Grid>
        </Stack>

        <ConfirmDialog
          open={confirmOpen}
          title="Salvar alterações do perfil?"
          description="Seus dados cadastrais e preferências de acesso serão atualizados imediatamente."
          confirmLabel="Salvar"
          isLoading={saving}
          onCancel={() => setConfirmOpen(false)}
          onConfirm={handleConfirmSave}
        />
      </AppShell>
  );
}
