'use client';

import React, { useMemo, useState } from 'react';
import Link from 'next/link';
import { usePathname, useRouter } from 'next/navigation';
import AccountBalanceWalletIcon from '@mui/icons-material/AccountBalanceWallet';
import AccountCircleIcon from '@mui/icons-material/AccountCircle';
import DarkModeIcon from '@mui/icons-material/DarkMode';
import DashboardIcon from '@mui/icons-material/Dashboard';
import FitnessCenterIcon from '@mui/icons-material/FitnessCenter';
import GroupIcon from '@mui/icons-material/Group';
import LightModeIcon from '@mui/icons-material/LightMode';
import LogoutIcon from '@mui/icons-material/Logout';
import MenuIcon from '@mui/icons-material/Menu';
import PaletteIcon from '@mui/icons-material/Palette';
import PersonIcon from '@mui/icons-material/Person';
import PrivacyTipIcon from '@mui/icons-material/PrivacyTip';
import ReceiptLongIcon from '@mui/icons-material/ReceiptLong';
import SchoolIcon from '@mui/icons-material/School';
import SportsMartialArtsIcon from '@mui/icons-material/SportsMartialArts';
import WhatsAppIcon from '@mui/icons-material/WhatsApp';
import AppBar from '@mui/material/AppBar';
import Avatar from '@mui/material/Avatar';
import Box from '@mui/material/Box';
import Chip from '@mui/material/Chip';
import Divider from '@mui/material/Divider';
import Drawer from '@mui/material/Drawer';
import IconButton from '@mui/material/IconButton';
import LinearProgress from '@mui/material/LinearProgress';
import List from '@mui/material/List';
import ListItem from '@mui/material/ListItem';
import ListItemButton from '@mui/material/ListItemButton';
import ListItemIcon from '@mui/material/ListItemIcon';
import ListItemText from '@mui/material/ListItemText';
import Toolbar from '@mui/material/Toolbar';
import Tooltip from '@mui/material/Tooltip';
import Typography from '@mui/material/Typography';
import { useIsFetching, useIsMutating } from '@tanstack/react-query';
import { useAuth } from '@/lib/auth/AuthContext';
import { useI18n } from '@/lib/i18n';
import { useTenantTheme } from '@/lib/theme/TenantThemeProvider';

const DRAWER_WIDTH = 260;

interface NavItem {
  labelKey: string;
  href: string;
  icon: React.ReactNode;
}

export function AppShell({ children }: Readonly<{ children: React.ReactNode }>) {
  const [mobileOpen, setMobileOpen] = useState(false);
  const pathname = usePathname();
  const router = useRouter();
  const { user, logout } = useAuth();
  const { branding, colorMode, toggleColorMode } = useTenantTheme();
  const { t } = useI18n();
  const isFetching = useIsFetching();
  const isMutating = useIsMutating();
  const isBusy = isFetching > 0 || isMutating > 0;

  const navItems = useMemo<NavItem[]>(() => {
    switch (user?.role) {
      case 'Admin':
        return [
          { labelKey: 'nav.adminDashboard', href: '/admin', icon: <DashboardIcon /> },
          { labelKey: 'nav.adminStudents', href: '/admin/students', icon: <GroupIcon /> },
          { labelKey: 'nav.adminTeachers', href: '/admin/teachers', icon: <SchoolIcon /> },
          { labelKey: 'nav.adminModalities', href: '/admin/modalities', icon: <FitnessCenterIcon /> },
          { labelKey: 'nav.adminBilling', href: '/admin/billing', icon: <AccountBalanceWalletIcon /> },
          { labelKey: 'nav.adminWhatsapp', href: '/admin/whatsapp', icon: <WhatsAppIcon /> },
          { labelKey: 'nav.adminBranding', href: '/admin/branding', icon: <PaletteIcon /> },
          { labelKey: 'nav.profile', href: '/perfil', icon: <AccountCircleIcon /> },
        ];
      case 'Teacher':
        return [
          { labelKey: 'nav.teacherStudents', href: '/teacher', icon: <GroupIcon /> },
          { labelKey: 'nav.profile', href: '/perfil', icon: <AccountCircleIcon /> },
        ];
      case 'Member':
        return [
          { labelKey: 'nav.portalHome', href: '/portal', icon: <PersonIcon /> },
          { labelKey: 'nav.portalInvoices', href: '/portal?tab=financial', icon: <ReceiptLongIcon /> },
          { labelKey: 'nav.portalLgpd', href: '/portal?tab=lgpd', icon: <PrivacyTipIcon /> },
          { labelKey: 'nav.profile', href: '/perfil', icon: <AccountCircleIcon /> },
        ];
      default:
        return [];
    }
  }, [user?.role]);

  const handleLogout = () => {
    logout();
    router.push('/login');
  };

  const academyName = branding?.name || t('common.appName');
  const roleLabel = user?.role ? t(`common.roles.${user.role}`) : '';
  const displayName = user?.fullName || user?.email || '';

  const drawerContent = (
    <Box sx={{ display: 'flex', flexDirection: 'column', height: '100%' }}>
      <Toolbar sx={{ gap: 1.5, px: 2 }}>
        {branding?.logoUrl ? (
          <Avatar src={branding.logoUrl} alt={academyName} sx={{ width: 36, height: 36 }} />
        ) : (
          <Avatar sx={{ bgcolor: 'primary.main', width: 36, height: 36 }}>
            <SportsMartialArtsIcon fontSize="small" />
          </Avatar>
        )}
        <Box sx={{ minWidth: 0 }}>
          <Typography variant="subtitle1" noWrap fontWeight={700}>
            {academyName}
          </Typography>
        </Box>
      </Toolbar>
      <Divider />
      <List sx={{ flexGrow: 1, py: 1 }}>
        {navItems.map((item) => {
          const isSelected =
            pathname === item.href ||
            (item.href !== '/admin' &&
              item.href !== '/portal' &&
              item.href !== '/teacher' &&
              item.href !== '/perfil' &&
              pathname?.startsWith(`${item.href}/`));
          return (
            <ListItem key={item.href} disablePadding sx={{ px: 1, mb: 0.5 }}>
              <ListItemButton
                component={Link}
                href={item.href}
                selected={isSelected}
                onClick={() => setMobileOpen(false)}
                sx={{ borderRadius: 2 }}
              >
                <ListItemIcon sx={{ minWidth: 40 }}>{item.icon}</ListItemIcon>
                <ListItemText primary={t(item.labelKey)} />
              </ListItemButton>
            </ListItem>
          );
        })}
      </List>
      <Divider />
      <Box sx={{ p: 2 }}>
        <ListItemButton onClick={handleLogout} sx={{ borderRadius: 2 }}>
          <ListItemIcon sx={{ minWidth: 40 }}>
            <LogoutIcon />
          </ListItemIcon>
          <ListItemText primary={t('common.logout')} />
        </ListItemButton>
      </Box>
    </Box>
  );

  return (
    <Box sx={{ display: 'flex', minHeight: '100vh', bgcolor: 'background.default' }}>
      <AppBar
        position="fixed"
        sx={{
          width: { md: `calc(100% - ${DRAWER_WIDTH}px)` },
          ml: { md: `${DRAWER_WIDTH}px` },
        }}
      >
        <Toolbar>
          <IconButton
            color="inherit"
            aria-label={t('common.menu')}
            edge="start"
            onClick={() => setMobileOpen((prev) => !prev)}
            sx={{ mr: 2, display: { md: 'none' } }}
          >
            <MenuIcon />
          </IconButton>
          <Typography variant="h6" noWrap component="div" sx={{ flexGrow: 1 }}>
            {academyName}
          </Typography>
          <Tooltip title={colorMode === 'dark' ? 'Modo claro' : 'Modo escuro'}>
            <IconButton color="inherit" onClick={toggleColorMode} aria-label="Alternar tema">
              {colorMode === 'dark' ? <LightModeIcon /> : <DarkModeIcon />}
            </IconButton>
          </Tooltip>
          {user && (
            <Box sx={{ display: 'flex', alignItems: 'center', gap: 1.5, ml: 1 }}>
              <Chip
                label={roleLabel}
                size="small"
                color="secondary"
                sx={{ color: 'common.white', fontWeight: 600 }}
              />
              <Tooltip title={t('nav.profile')}>
                <Box
                  component={Link}
                  href="/perfil"
                  sx={{
                    display: 'flex',
                    alignItems: 'center',
                    gap: 1,
                    color: 'inherit',
                    textDecoration: 'none',
                  }}
                >
                  <Avatar src={user.avatarUrl ?? undefined} sx={{ width: 30, height: 30, fontSize: 14 }}>
                    {displayName.slice(0, 1).toUpperCase()}
                  </Avatar>
                  <Typography variant="body2" sx={{ display: { xs: 'none', sm: 'block' } }}>
                    {displayName}
                  </Typography>
                </Box>
              </Tooltip>
              <Tooltip title={t('common.logout')}>
                <IconButton color="inherit" onClick={handleLogout} aria-label={t('common.logout')}>
                  <LogoutIcon />
                </IconButton>
              </Tooltip>
            </Box>
          )}
        </Toolbar>
        {isBusy && <LinearProgress color="secondary" />}
      </AppBar>

      <Box component="nav" sx={{ width: { md: DRAWER_WIDTH }, flexShrink: { md: 0 } }}>
        <Drawer
          variant="temporary"
          open={mobileOpen}
          onClose={() => setMobileOpen(false)}
          ModalProps={{ keepMounted: true }}
          sx={{
            display: { xs: 'block', md: 'none' },
            '& .MuiDrawer-paper': { boxSizing: 'border-box', width: DRAWER_WIDTH },
          }}
        >
          {drawerContent}
        </Drawer>
        <Drawer
          variant="permanent"
          open
          sx={{
            display: { xs: 'none', md: 'block' },
            '& .MuiDrawer-paper': { boxSizing: 'border-box', width: DRAWER_WIDTH },
          }}
        >
          {drawerContent}
        </Drawer>
      </Box>

      <Box
        component="main"
        sx={{
          flexGrow: 1,
          p: { xs: 2, sm: 3 },
          width: { md: `calc(100% - ${DRAWER_WIDTH}px)` },
        }}
      >
        <Toolbar />
        {children}
      </Box>
    </Box>
  );
}
