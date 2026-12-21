'use client';

import React, { useEffect, useState } from 'react';
import {
  Alert,
  Button,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  FormControl,
  FormControlLabel,
  InputLabel,
  MenuItem,
  Select,
  Stack,
  Switch,
  TextField,
  Typography,
} from '@mui/material';
import { sanitizeEmailOrIdentifier } from '@dojomaster/shared/sanitizers';
import { apiClient } from '@/lib/api/client';
import type {
  PlanDto,
  QuickCreateStudentResponse,
  StudentDetailDto,
} from '@/lib/api/types';

export interface QuickCreateStudentDialogProps {
  open: boolean;
  plans: PlanDto[];
  onClose: () => void;
  onSuccess: (message: string) => void;
  onError: (err: unknown) => void;
}

export function QuickCreateStudentDialog({
  open,
  plans,
  onClose,
  onSuccess,
  onError,
}: QuickCreateStudentDialogProps) {
  const [fullName, setFullName] = useState('');
  const [cpf, setCpf] = useState('');
  const [birthDate, setBirthDate] = useState('2000-01-01');
  const [sex, setSex] = useState<'M' | 'F'>('M');
  const [email, setEmail] = useState('');
  const [phone, setPhone] = useState('');
  const [isExempt, setIsExempt] = useState(false);
  const [planId, setPlanId] = useState('');
  const [paymentMethod, setPaymentMethod] = useState<'Pix' | 'BoletoBolix' | 'Cash' | 'PosCard'>('Pix');
  const [dueDay, setDueDay] = useState('10');
  const [saving, setSaving] = useState(false);
  const [createdTempPassword, setCreatedTempPassword] = useState<string | null>(null);

  useEffect(() => {
    if (!open) {
      setFullName('');
      setCpf('');
      setBirthDate('2000-01-01');
      setSex('M');
      setEmail('');
      setPhone('');
      setIsExempt(false);
      setPlanId('');
      setPaymentMethod('Pix');
      setDueDay('10');
      setCreatedTempPassword(null);
    }
  }, [open]);

  const handleSave = async () => {
    if (!fullName.trim() || !birthDate) {
      return;
    }

    setSaving(true);
    try {
      const result = await apiClient.post<QuickCreateStudentResponse>('/api/students/quick', {
        fullName: fullName.trim(),
        cpf: cpf.trim() || null,
        birthDate,
        sex,
        email: email.trim() ? sanitizeEmailOrIdentifier(email) : null,
        phone: phone.trim() || null,
        isExempt,
        planId: !isExempt && planId ? planId : null,
        paymentMethod,
        dueDay: Number.parseInt(dueDay, 10) || 10,
      });

      if (result.temporaryPassword) {
        setCreatedTempPassword(result.temporaryPassword);
        onSuccess('Aluno cadastrado com sucesso! Anote a senha temporária exibida.');
      } else {
        onSuccess('Aluno cadastrado com sucesso!');
        onClose();
      }
    } catch (err) {
      onError(err);
    } finally {
      setSaving(false);
    }
  };

  return (
    <Dialog open={open} onClose={onClose} fullWidth maxWidth="sm">
      <DialogTitle>Cadastro rápido de aluno</DialogTitle>
      <DialogContent>
        {createdTempPassword ? (
          <Stack spacing={2} sx={{ mt: 1 }}>
            <Alert severity="success">
              Aluno cadastrado! Como o acesso foi criado pelo administrador, compartilhe a senha
              temporária abaixo (ela só é exibida uma vez e o aluno deverá trocá-la no primeiro
              login):
            </Alert>
            <Typography
              variant="h6"
              fontFamily="monospace"
              sx={{ p: 2, bgcolor: 'action.hover', borderRadius: 1, textAlign: 'center' }}
            >
              {createdTempPassword}
            </Typography>
          </Stack>
        ) : (
          <Stack spacing={2} sx={{ mt: 1 }}>
            <TextField
              label="Nome completo"
              value={fullName}
              onChange={(e) => setFullName(e.target.value)}
              required
              fullWidth
            />
            <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
              <TextField
                label="CPF (opcional)"
                value={cpf}
                onChange={(e) => setCpf(e.target.value)}
                fullWidth
              />
              <TextField
                label="Data de nascimento"
                type="date"
                value={birthDate}
                onChange={(e) => setBirthDate(e.target.value)}
                slotProps={{ inputLabel: { shrink: true } }}
                required
                fullWidth
              />
              <FormControl fullWidth>
                <InputLabel id="quick-sex-label">Sexo</InputLabel>
                <Select
                  labelId="quick-sex-label"
                  label="Sexo"
                  value={sex}
                  onChange={(e) => setSex(e.target.value as 'M' | 'F')}
                >
                  <MenuItem value="M">Masculino</MenuItem>
                  <MenuItem value="F">Feminino</MenuItem>
                </Select>
              </FormControl>
            </Stack>
            <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
              <TextField
                label="E-mail (opcional)"
                value={email}
                onChange={(e) => setEmail(e.target.value)}
                fullWidth
              />
              <TextField
                label="WhatsApp (opcional)"
                value={phone}
                onChange={(e) => setPhone(e.target.value)}
                fullWidth
              />
            </Stack>
            <FormControlLabel
              control={
                <Switch checked={isExempt} onChange={(e) => setIsExempt(e.target.checked)} />
              }
              label="Aluno bolsista / isento de cobrança"
            />
            {!isExempt && plans.length > 0 && (
              <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
                <FormControl fullWidth>
                  <InputLabel id="quick-plan-label">Plano inicial (opcional)</InputLabel>
                  <Select
                    labelId="quick-plan-label"
                    label="Plano inicial (opcional)"
                    value={planId}
                    onChange={(e) => setPlanId(e.target.value)}
                  >
                    <MenuItem value="">Sem plano inicial</MenuItem>
                    {plans
                      .filter((p) => p.isActive)
                      .map((p) => (
                        <MenuItem key={p.id} value={p.id}>
                          {p.name}
                        </MenuItem>
                      ))}
                  </Select>
                </FormControl>
                <FormControl fullWidth>
                  <InputLabel id="quick-method-label">Pagamento</InputLabel>
                  <Select
                    labelId="quick-method-label"
                    label="Pagamento"
                    value={paymentMethod}
                    onChange={(e) =>
                      setPaymentMethod(
                        e.target.value as 'Pix' | 'BoletoBolix' | 'Cash' | 'PosCard'
                      )
                    }
                  >
                    <MenuItem value="Pix">Pix</MenuItem>
                    <MenuItem value="BoletoBolix">Boleto / Bolix</MenuItem>
                    <MenuItem value="Cash">Dinheiro</MenuItem>
                    <MenuItem value="PosCard">Maquininha</MenuItem>
                  </Select>
                </FormControl>
                <TextField
                  label="Dia venc."
                  type="number"
                  value={dueDay}
                  onChange={(e) => setDueDay(e.target.value)}
                  slotProps={{ htmlInput: { min: 1, max: 28 } }}
                  sx={{ width: 120 }}
                />
              </Stack>
            )}
          </Stack>
        )}
      </DialogContent>
      <DialogActions>
        {createdTempPassword ? (
          <Button variant="contained" onClick={onClose}>
            Concluir
          </Button>
        ) : (
          <>
            <Button onClick={onClose} disabled={saving}>
              Cancelar
            </Button>
            <Button
              variant="contained"
              onClick={handleSave}
              disabled={saving || !fullName.trim()}
            >
              Cadastrar
            </Button>
          </>
        )}
      </DialogActions>
    </Dialog>
  );
}

export interface EditStudentDialogProps {
  student: StudentDetailDto | null;
  onClose: () => void;
  onSuccess: (message: string) => void;
  onError: (err: unknown) => void;
}

export function EditStudentDialog({
  student,
  onClose,
  onSuccess,
  onError,
}: EditStudentDialogProps) {
  const [fullName, setFullName] = useState('');
  const [email, setEmail] = useState('');
  const [phone, setPhone] = useState('');
  const [isExempt, setIsExempt] = useState(false);
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    if (student) {
      setFullName(student.fullName);
      setEmail(student.email ?? '');
      setPhone(student.phone ?? '');
      setIsExempt(Boolean(student.isExempt));
    }
  }, [student]);

  const handleSave = async () => {
    if (!student || !fullName.trim()) {
      return;
    }

    setSaving(true);
    try {
      await apiClient.put(`/api/students/${student.id}`, {
        fullName: fullName.trim(),
        email: email.trim() ? sanitizeEmailOrIdentifier(email) : null,
        phone: phone.trim() || null,
        isExempt,
      });
      onSuccess('Cadastro do aluno atualizado com sucesso.');
      onClose();
    } catch (err) {
      onError(err);
    } finally {
      setSaving(false);
    }
  };

  return (
    <Dialog open={Boolean(student)} onClose={onClose} fullWidth maxWidth="sm">
      <DialogTitle>Editar cadastro do aluno</DialogTitle>
      <DialogContent>
        <Stack spacing={2} sx={{ mt: 1 }}>
          <TextField
            label="Nome completo"
            value={fullName}
            onChange={(e) => setFullName(e.target.value)}
            required
            fullWidth
          />
          <TextField
            label="E-mail"
            value={email}
            onChange={(e) => setEmail(e.target.value)}
            fullWidth
          />
          <TextField
            label="Telefone / WhatsApp"
            value={phone}
            onChange={(e) => setPhone(e.target.value)}
            fullWidth
          />
          <FormControlLabel
            control={<Switch checked={isExempt} onChange={(e) => setIsExempt(e.target.checked)} />}
            label="Bolsista / Isento de cobranças"
          />
          {isExempt && !student?.isExempt && (
            <Alert severity="warning">
              Ao marcar este aluno como bolsista/isento, todas as assinaturas ativas e faturas em
              aberto vinculadas a ele serão canceladas automaticamente.
            </Alert>
          )}
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={saving}>
          Cancelar
        </Button>
        <Button variant="contained" onClick={handleSave} disabled={saving || !fullName.trim()}>
          Salvar alterações
        </Button>
      </DialogActions>
    </Dialog>
  );
}
