import { alpha, createTheme } from '@mui/material/styles'

export const pokerTokens = {
  color: {
    primary: '#1565C0',
    primaryLight: '#E3F2FD',
    success: '#2E7D32',
    warning: '#ED6C02',
    error: '#C62828',
    neutral: '#455A64',
  },
  radius: {
    small: 6,
    medium: 12,
    large: 20,
  },
  shadow: {
    raised: '0 8px 24px rgba(15, 23, 42, 0.12)',
  },
} as const

export const theme = createTheme({
  palette: {
    mode: 'light',
    primary: {
      main: pokerTokens.color.primary,
    },
    success: {
      main: pokerTokens.color.success,
    },
    warning: {
      main: pokerTokens.color.warning,
    },
    error: {
      main: pokerTokens.color.error,
    },
    text: {
      primary: '#102A43',
      secondary: '#486581',
    },
    background: {
      default: '#F5F7FA',
      paper: '#FFFFFF',
    },
  },
  typography: {
    fontFamily: '"Inter", "Segoe UI", Arial, sans-serif',
    h1: { fontSize: '2rem', fontWeight: 700, lineHeight: 1.25 },
    h2: { fontSize: '1.5rem', fontWeight: 700, lineHeight: 1.35 },
    h3: { fontSize: '1.25rem', fontWeight: 700, lineHeight: 1.4 },
    button: { fontWeight: 700, textTransform: 'none' },
  },
  shape: {
    borderRadius: pokerTokens.radius.medium,
  },
  spacing: 8,
  components: {
    MuiCssBaseline: {
      styleOverrides: {
        body: {
          backgroundColor: '#F5F7FA',
        },
      },
    },
    MuiButton: {
      styleOverrides: {
        root: {
          minHeight: 44,
          borderRadius: pokerTokens.radius.small,
          '&.Mui-focusVisible': {
            outline: '3px solid #0B63CE',
            outlineOffset: '3px',
            boxShadow: 'none',
            textDecoration: 'none',
          },
          '&.Mui-focusVisible.MuiButton-contained': {
            backgroundColor: '#1565C0',
            color: '#FFFFFF',
          },
          '&.Mui-focusVisible.MuiButton-outlined': {
            backgroundColor: '#FFFFFF',
            color: '#102A43',
          },
          '&.Mui-focusVisible .MuiTouchRipple-root': {
            display: 'none',
          },
          '&.MuiButton-root.MuiButton-text': {
            color: '#102A43',
          },
          '&.MuiButton-containedPrimary': {
            color: '#FFFFFF',
          },
        },
      },
    },
    MuiTextField: {
      defaultProps: {
        fullWidth: true,
      },
    },
    MuiPaper: {
      styleOverrides: {
        rounded: {
          boxShadow: pokerTokens.shadow.raised,
        },
      },
    },
    MuiTableCell: {
      styleOverrides: {
        head: {
          backgroundColor: alpha(pokerTokens.color.primary, 0.08),
          fontWeight: 700,
        },
      },
    },
  },
  breakpoints: {
    values: {
      xs: 0,
      sm: 600,
      md: 900,
      lg: 1200,
      xl: 1536,
    },
  },
})
