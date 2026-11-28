'use client';

import React, { useCallback, useEffect, useRef, useState } from 'react';
import DeleteOutlineIcon from '@mui/icons-material/DeleteOutline';
import DrawIcon from '@mui/icons-material/Draw';
import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import FormHelperText from '@mui/material/FormHelperText';
import Paper from '@mui/material/Paper';
import Stack from '@mui/material/Stack';
import Typography from '@mui/material/Typography';
import { useI18n } from '@/lib/i18n';

export interface SignatureCanvasProps {
  label: string;
  value?: string | null;
  onChange: (base64Png: string | null) => void;
  required?: boolean;
  error?: boolean;
  helperText?: string;
  height?: number;
  dataTestId?: string;
}

export function SignatureCanvas({
  label,
  value = null,
  onChange,
  required = false,
  error = false,
  helperText,
  height = 160,
  dataTestId,
}: SignatureCanvasProps) {
  const { t } = useI18n();
  const canvasRef = useRef<HTMLCanvasElement | null>(null);
  const isDrawingRef = useRef(false);
  const [isEmpty, setIsEmpty] = useState(!value);

  useEffect(() => {
    setIsEmpty(!value);
  }, [value]);

  const configureContext = useCallback((ctx: CanvasRenderingContext2D) => {
    ctx.strokeStyle = '#111827';
    ctx.lineWidth = 2.2;
    ctx.lineCap = 'round';
    ctx.lineJoin = 'round';
  }, []);

  const getCanvasPoint = useCallback(
    (clientX: number, clientY: number): { x: number; y: number } | null => {
      const canvas = canvasRef.current;
      if (!canvas) {
        return null;
      }
      const rect = canvas.getBoundingClientRect();
      const scaleX = rect.width > 0 ? canvas.width / rect.width : 1;
      const scaleY = rect.height > 0 ? canvas.height / rect.height : 1;
      return {
        x: (clientX - rect.left) * scaleX,
        y: (clientY - rect.top) * scaleY,
      };
    },
    []
  );

  const exportSignature = useCallback(() => {
    const canvas = canvasRef.current;
    if (!canvas) {
      return;
    }
    try {
      const dataUrl = canvas.toDataURL('image/png');
      onChange(dataUrl);
    } catch {
      // Fallback for non-canvas environments
      onChange(null);
    }
  }, [onChange]);

  const handlePointerDown = (event: React.PointerEvent<HTMLCanvasElement>) => {
    const canvas = canvasRef.current;
    if (!canvas) {
      return;
    }
    const ctx = canvas.getContext('2d');
    const point = getCanvasPoint(event.clientX, event.clientY);
    if (!ctx || !point) {
      return;
    }

    if (typeof canvas.setPointerCapture === 'function') {
      try {
        canvas.setPointerCapture(event.pointerId);
      } catch {
        // Ignore if pointer capture is unsupported
      }
    }

    configureContext(ctx);
    ctx.beginPath();
    ctx.moveTo(point.x, point.y);
    // Draw an initial dot so single taps also register a visible mark
    ctx.lineTo(point.x + 0.5, point.y + 0.5);
    ctx.stroke();

    isDrawingRef.current = true;
    setIsEmpty(false);
  };

  const handlePointerMove = (event: React.PointerEvent<HTMLCanvasElement>) => {
    if (!isDrawingRef.current) {
      return;
    }
    const canvas = canvasRef.current;
    if (!canvas) {
      return;
    }
    const ctx = canvas.getContext('2d');
    const point = getCanvasPoint(event.clientX, event.clientY);
    if (!ctx || !point) {
      return;
    }

    configureContext(ctx);
    ctx.lineTo(point.x, point.y);
    ctx.stroke();
  };

  const finishStroke = (event?: React.PointerEvent<HTMLCanvasElement>) => {
    if (!isDrawingRef.current) {
      return;
    }
    isDrawingRef.current = false;

    const canvas = canvasRef.current;
    if (canvas && event && typeof canvas.releasePointerCapture === 'function') {
      try {
        canvas.releasePointerCapture(event.pointerId);
      } catch {
        // Ignore if pointer was not captured
      }
    }

    exportSignature();
  };

  const handleClear = () => {
    const canvas = canvasRef.current;
    if (canvas) {
      const ctx = canvas.getContext('2d');
      if (ctx) {
        ctx.clearRect(0, 0, canvas.width, canvas.height);
      }
    }
    isDrawingRef.current = false;
    setIsEmpty(true);
    onChange(null);
  };

  return (
    <Box data-testid={dataTestId}>
      <Stack
        direction="row"
        alignItems="center"
        justifyContent="space-between"
        sx={{ mb: 1 }}
      >
        <Typography
          variant="subtitle2"
          component="label"
          color={error ? 'error' : 'text.primary'}
          sx={{ display: 'flex', alignItems: 'center', gap: 0.75 }}
        >
          <DrawIcon fontSize="small" color={error ? 'error' : 'primary'} />
          {label}
          {required ? ' *' : ''}
        </Typography>

        <Button
          type="button"
          size="small"
          variant="text"
          color="inherit"
          startIcon={<DeleteOutlineIcon fontSize="small" />}
          onClick={handleClear}
          disabled={isEmpty}
        >
          {t('enrollment.signature.clear')}
        </Button>
      </Stack>

      <Paper
        variant="outlined"
        sx={{
          position: 'relative',
          overflow: 'hidden',
          borderColor: error ? 'error.main' : 'divider',
          borderWidth: error ? 2 : 1,
          bgcolor: '#FFFFFF',
          borderRadius: 1.5,
        }}
      >
        <canvas
          ref={canvasRef}
          width={600}
          height={height}
          aria-label={label}
          onPointerDown={handlePointerDown}
          onPointerMove={handlePointerMove}
          onPointerUp={finishStroke}
          onPointerLeave={finishStroke}
          onPointerCancel={finishStroke}
          style={{
            display: 'block',
            width: '100%',
            height: `${height}px`,
            cursor: 'crosshair',
            touchAction: 'none',
          }}
        />

        {isEmpty && (
          <Typography
            variant="caption"
            color="text.disabled"
            sx={{
              position: 'absolute',
              inset: 0,
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'center',
              pointerEvents: 'none',
              userSelect: 'none',
            }}
          >
            {t('enrollment.signature.placeholder')}
          </Typography>
        )}
      </Paper>

      {helperText && (
        <FormHelperText error={error} sx={{ mx: 0.5 }}>
          {helperText}
        </FormHelperText>
      )}
    </Box>
  );
}
