'use client';

import React, { useEffect, useState } from 'react';
import {
  Button,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  FormControl,
  InputLabel,
  MenuItem,
  Select,
  Stack,
  TextField,
} from '@mui/material';
import { apiClient } from '@/lib/api/client';
import type { PlanDto, StudentDetailDto, SubscriptionDto } from '@/lib/api/types';

type StandalonePaymentMethod = 'Pix' | 'BoletoBolix' | 'Cash' | 'PosCard';
type SubscriptionPaymentMethod =
  | 'BoletoBolix'
  | 'Pix'
  | 'CreditCardRecurring'
  | 'PosCard'
  | 'Cash';

export interface StandaloneInvoiceDialogProps {
  open: boolean;
  students: StudentDetailDto[];
  onClose: () => void;
  onSuccess: (message: string) => void;
  onError: (err: unknown) => void;
}

export function StandaloneInvoiceDialog({
  open,
  students,
  onClose,
  onSuccess,
  onError,
}: StandaloneInvoiceDialogProps) {
  const [studentId, setStudentId] = useState('');
  const [description, setDescription] = useState('');
  const [amountReais, setAmountReais] = useState('100.00');
  const [dueDate, setDueDate] = useState(() => new Date().toISOString().slice(0, 10));
  const [paymentMethod, setPaymentMethod] = useState<StandalonePaymentMethod>('Pix');
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    if (!open) {
      setStudentId('');
      setDescription('');
      setAmountReais('100.00');
      setPaymentMethod('Pix');
    }
  }, [open]);

  const handleSave = async () => {
    const amountCents = Math.round(Number.parseFloat(amountReais.replace(',', '.')) * 100);
    if (!studentId || !description.trim() || !Number.isFinite(amountCents) || amountCents <= 0) {
      return;
    }

    setSaving(true);
    try {
      await apiClient.post('/api/invoices/standalone', {
        studentId,
        description: description.trim(),
        amountCents,
        dueDate,
        paymentMethod,
      });
      onSuccess('Cobrança avulsa gerada com sucesso.');
      onClose();
    } catch (err) {
      onError(err);
    } finally {
      setSaving(false);
    }
  };

  return (
    <Dialog open={open} onClose={onClose} fullWidth maxWidth="xs">
      <DialogTitle>Nova cobrança avulsa</DialogTitle>
      <DialogContent>
        <Stack spacing={2} sx={{ mt: 1 }}>
          <FormControl fullWidth required>
            <InputLabel id="standalone-student-label">Aluno</InputLabel>
            <Select
              labelId="standalone-student-label"
              label="Aluno"
              value={studentId}
              onChange={(e) => setStudentId(e.target.value)}
            >
              {students
                .filter((s) => !s.isExempt)
                .map((s) => (
                  <MenuItem key={s.id} value={s.id}>
                    {s.fullName}
                  </MenuItem>
                ))}
            </Select>
          </FormControl>
          <TextField
            label="Descrição (ex: Taxa de matrícula, Kimono, Diária)"
            value={description}
            onChange={(e) => setDescription(e.target.value)}
            required
            fullWidth
          />
          <TextField
            label="Valor (R$)"
            value={amountReais}
            onChange={(e) => setAmountReais(e.target.value)}
            required
            fullWidth
          />
          <TextField
            label="Vencimento"
            type="date"
            value={dueDate}
            onChange={(e) => setDueDate(e.target.value)}
            slotProps={{ inputLabel: { shrink: true } }}
            required
            fullWidth
          />
          <FormControl fullWidth>
            <InputLabel id="standalone-method-label">Forma de pagamento</InputLabel>
            <Select
              labelId="standalone-method-label"
              label="Forma de pagamento"
              value={paymentMethod}
              onChange={(e) => setPaymentMethod(e.target.value as StandalonePaymentMethod)}
            >
              <MenuItem value="Pix">Pix</MenuItem>
              <MenuItem value="BoletoBolix">Boleto / Bolix</MenuItem>
              <MenuItem value="Cash">Dinheiro</MenuItem>
              <MenuItem value="PosCard">Maquininha</MenuItem>
            </Select>
          </FormControl>
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={saving}>
          Cancelar
        </Button>
        <Button
          variant="contained"
          onClick={handleSave}
          disabled={saving || !studentId || !description.trim()}
        >
          Gerar cobrança
        </Button>
      </DialogActions>
    </Dialog>
  );
}

export interface EditSubscriptionDialogProps {
  subscription: SubscriptionDto | null;
  plans: PlanDto[];
  onClose: () => void;
  onSuccess: (message: string) => void;
  onError: (err: unknown) => void;
}

export function EditSubscriptionDialog({
  subscription,
  plans,
  onClose,
  onSuccess,
  onError,
}: EditSubscriptionDialogProps) {
  const [planId, setPlanId] = useState('');
  const [paymentMethod, setPaymentMethod] = useState<SubscriptionPaymentMethod>('Pix');
  const [dueDay, setDueDay] = useState('10');
  const [discountReais, setDiscountReais] = useState('0');
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    if (subscription) {
      setPlanId(subscription.planId);
      setPaymentMethod(
        typeof subscription.paymentMethod === 'string'
          ? (subscription.paymentMethod as SubscriptionPaymentMethod)
          : 'Pix'
      );
      setDueDay(String(subscription.dueDay));
      setDiscountReais((subscription.discountCents / 100).toFixed(2));
    }
  }, [subscription]);

  const handleSave = async () => {
    if (!subscription) return;
    const parsedDue = Number.parseInt(dueDay, 10);
    const parsedDiscountCents = Math.max(
      0,
      Math.round((Number.parseFloat(discountReais.replace(',', '.')) || 0) * 100)
    );

    setSaving(true);
    try {
      await apiClient.put(`/api/subscriptions/${subscription.id}`, {
        planId,
        paymentMethod,
        dueDay: parsedDue,
        discountCents: parsedDiscountCents,
      });
      onSuccess('Assinatura atualizada com sucesso.');
      onClose();
    } catch (err) {
      onError(err);
    } finally {
      setSaving(false);
    }
  };

  return (
    <Dialog open={Boolean(subscription)} onClose={onClose} fullWidth maxWidth="xs">
      <DialogTitle>Editar assinatura</DialogTitle>
      <DialogContent>
        <Stack spacing={2} sx={{ mt: 1 }}>
          <FormControl fullWidth>
            <InputLabel id="edit-sub-plan-label">Plano</InputLabel>
            <Select
              labelId="edit-sub-plan-label"
              label="Plano"
              value={planId}
              onChange={(e) => setPlanId(e.target.value)}
            >
              {plans
                .filter((p) => p.isActive || p.id === subscription?.planId)
                .map((p) => (
                  <MenuItem key={p.id} value={p.id}>
                    {p.name}
                  </MenuItem>
                ))}
            </Select>
          </FormControl>
          <FormControl fullWidth>
            <InputLabel id="edit-sub-method-label">Forma de pagamento</InputLabel>
            <Select
              labelId="edit-sub-method-label"
              label="Forma de pagamento"
              value={paymentMethod}
              onChange={(e) => setPaymentMethod(e.target.value as SubscriptionPaymentMethod)}
            >
              <MenuItem value="Pix">Pix</MenuItem>
              <MenuItem value="BoletoBolix">Boleto / Bolix</MenuItem>
              <MenuItem value="PosCard">Maquininha</MenuItem>
              <MenuItem value="Cash">Dinheiro</MenuItem>
            </Select>
          </FormControl>
          <TextField
            label="Dia de vencimento (1 a 28)"
            type="number"
            value={dueDay}
            onChange={(e) => setDueDay(e.target.value)}
            slotProps={{ htmlInput: { min: 1, max: 28 } }}
            fullWidth
          />
          <TextField
            label="Desconto (R$)"
            value={discountReais}
            onChange={(e) => setDiscountReais(e.target.value)}
            fullWidth
          />
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={saving}>
          Cancelar
        </Button>
        <Button variant="contained" onClick={handleSave} disabled={saving}>
          Salvar alterações
        </Button>
      </DialogActions>
    </Dialog>
  );
}
