import { useState } from 'react'
import {
  Box,
  Button,
  FormControl,
  FormControlLabel,
  Grid,
  MenuItem,
  Paper,
  Radio,
  RadioGroup,
  Stack,
  Tab,
  Tabs,
  TextField,
  Typography,
} from '@mui/material'
import { ConfirmDialog } from '../components/ConfirmDialog'
import { StatusAlert } from '../components/StatusAlert'
import {
  convertExactUnitsToPoints,
  formatPointEquivalent,
  validateBuyInUnits,
  validateExpenseCents,
  validateReturnUnits,
  validateSignedPoints,
  validateWholePoints,
  type ValidationResult,
} from '../utils/financialPrecision'

type Feedback = { key: string; message: string } | null

function ValidationStatus({
  result,
  feedback,
  draftKey,
}: {
  result: ValidationResult
  feedback: Feedback
  draftKey: string
}) {
  if (!result.valid) {
    return (
      <StatusAlert tone="error" title="Check input">
        {result.message}
      </StatusAlert>
    )
  }
  if (feedback?.key === draftKey) {
    return (
      <StatusAlert tone="success" title="Valid input">
        {feedback.message}
      </StatusAlert>
    )
  }
  return null
}

function BuyInPattern() {
  const [value, setValue] = useState('1.0')
  const [dialogOpen, setDialogOpen] = useState(false)
  const [feedback, setFeedback] = useState<Feedback>(null)
  const result = validateBuyInUnits(value, 200)
  const draftKey = value

  return (
    <Stack spacing={2}>
      <TextField
        label="Buy-in units"
        value={value}
        onChange={(event) => {
          setValue(event.target.value)
          setFeedback(null)
        }}
        error={!result.valid}
        helperText="200 points per buy-in · whole or half-unit increments · maximum 1,000 per purchase"
      />
      <ValidationStatus result={result} feedback={feedback} draftKey={draftKey} />
      <Button
        variant="contained"
        disabled={!result.valid}
        onClick={() => setDialogOpen(true)}
      >
        Preview buy-in
      </Button>
      <ConfirmDialog
        open={dialogOpen}
        title="Preview synthetic buy-in?"
        description={result.message}
        confirmLabel="Record preview"
        onCancel={() => setDialogOpen(false)}
        onConfirm={() => {
          setFeedback({ key: draftKey, message: result.message })
          setDialogOpen(false)
        }}
      />
    </Stack>
  )
}

function ReturnPattern() {
  const [mode, setMode] = useState<'points' | 'units'>('points')
  const [pointsPerBuyIn, setPointsPerBuyIn] = useState(300)
  const [pointsValue, setPointsValue] = useState('100')
  const [unitsValue, setUnitsValue] = useState('')
  const [unitsEdited, setUnitsEdited] = useState(false)
  const [feedback, setFeedback] = useState<Feedback>(null)
  const [modeSwitchMessage, setModeSwitchMessage] = useState('')

  const result =
    mode === 'points'
      ? validateWholePoints(pointsValue)
      : unitsEdited
        ? validateReturnUnits(unitsValue, pointsPerBuyIn)
        : validateWholePoints(pointsValue)
  const draftKey = `${pointsPerBuyIn}:${mode === 'points' ? `points:${pointsValue}` : `units:${unitsEdited ? unitsValue : pointsValue}`}`

  const changeMode = (nextMode: 'points' | 'units') => {
    if (nextMode === mode) return
    if (nextMode === 'units') {
      setUnitsValue(formatPointEquivalent(pointsValue, pointsPerBuyIn).replace('≈', ''))
      setUnitsEdited(false)
      setModeSwitchMessage('')
    } else if (unitsEdited) {
      const converted = convertExactUnitsToPoints(unitsValue, pointsPerBuyIn)
      if (converted === null) {
        setModeSwitchMessage(
          'This unit draft is blank or inexact. Correct it or explicitly discard it before switching to points.',
        )
        return
      }
      setPointsValue(converted)
      setUnitsEdited(false)
      setModeSwitchMessage('')
    }
    setMode(nextMode)
    setFeedback(null)
  }

  const resetInvalidUnitsDraft = () => {
    setUnitsValue(formatPointEquivalent(pointsValue, pointsPerBuyIn).replace('≈', ''))
    setUnitsEdited(false)
    setMode('points')
    setModeSwitchMessage('')
    setFeedback(null)
  }

  const pointDisplay = mode === 'units' && !unitsEdited
    ? formatPointEquivalent(pointsValue, pointsPerBuyIn)
    : null

  return (
    <Stack spacing={2}>
      <TextField
        select
        label="Points per buy-in"
        value={pointsPerBuyIn}
        onChange={(event) => {
          const ratio = Number(event.target.value)
          setPointsPerBuyIn(ratio)
          if (mode === 'units' && !unitsEdited) {
            setUnitsValue(formatPointEquivalent(pointsValue, ratio).replace('≈', ''))
          }
          setModeSwitchMessage('')
          setFeedback(null)
        }}
        helperText="Synthetic game ratio"
      >
        <MenuItem value={200}>200 points</MenuItem>
        <MenuItem value={300}>300 points</MenuItem>
      </TextField>
      <FormControl>
        <RadioGroup
          row
          value={mode}
          onChange={(event) => changeMode(event.target.value as 'points' | 'units')}
        >
          <FormControlLabel value="points" control={<Radio />} label="Whole points" />
          <FormControlLabel value="units" control={<Radio />} label="Buy-in units" />
        </RadioGroup>
      </FormControl>
      <TextField
        label={mode === 'points' ? 'Returned points' : 'Returned buy-in units'}
        value={mode === 'points' ? pointsValue : unitsValue}
        onChange={(event) => {
          if (mode === 'points') setPointsValue(event.target.value)
          else {
            setUnitsValue(event.target.value)
            setUnitsEdited(true)
          }
          setModeSwitchMessage('')
          setFeedback(null)
        }}
        error={!result.valid}
        helperText={
          mode === 'points'
            ? 'Enter zero explicitly for no returned points. Maximum: 100,000,000,000.'
            : `${pointsPerBuyIn} points per buy-in. Manual unit input must convert exactly; explicit zero is allowed.`
        }
      />
      {pointDisplay?.startsWith('≈') && (
        <StatusAlert tone="info" title="Approximate display">
          This equivalent is derived from the exact {pointsValue} points. Saving unchanged retains those points.
        </StatusAlert>
      )}
      {modeSwitchMessage && (
        <StatusAlert tone="warning" title="Unit draft preserved">
          {modeSwitchMessage}
        </StatusAlert>
      )}
      <ValidationStatus result={result} feedback={feedback} draftKey={draftKey} />
      {mode === 'units' && unitsEdited && !result.valid && (
        <Button variant="outlined" onClick={resetInvalidUnitsDraft}>
          Discard unit draft and restore {pointsValue} points
        </Button>
      )}
      <Button
        variant="contained"
        disabled={!result.valid}
        onClick={() => {
          const exactPoints = mode === 'points'
            ? pointsValue
            : unitsEdited
              ? convertExactUnitsToPoints(unitsValue, pointsPerBuyIn)
              : pointsValue
          if (exactPoints !== null) {
            setFeedback({
              key: draftKey,
              message: `Accepted: ${exactPoints} whole points are preserved exactly.`,
            })
          }
        }}
      >
        Validate return
      </Button>
    </Stack>
  )
}

function ExpensePattern() {
  const [value, setValue] = useState('100.00')
  const [description, setDescription] = useState('')
  const [payer, setPayer] = useState('Alex')
  const [feedback, setFeedback] = useState<Feedback>(null)
  const amountResult = validateExpenseCents(value)
  const draftKey = JSON.stringify([description, payer, value])
  const result: ValidationResult = !description.trim()
    ? { valid: false, message: 'Enter an expense description.' }
    : !payer.trim()
      ? { valid: false, message: 'Select or enter a payer.' }
      : amountResult

  return (
    <Stack spacing={2}>
      <TextField
        label="Expense description"
        value={description}
        onChange={(event) => {
          setDescription(event.target.value)
          setFeedback(null)
        }}
        error={!description.trim()}
        helperText={!description.trim() ? 'Expense description is required.' : 'Synthetic description'}
      />
      <TextField
        label="Payer"
        value={payer}
        onChange={(event) => {
          setPayer(event.target.value)
          setFeedback(null)
        }}
        error={!payer.trim()}
        helperText={!payer.trim() ? 'A payer is required.' : 'The payer must be included exactly once in the expense allocation.'}
      />
      <TextField
        label="Expense amount"
        value={value}
        onChange={(event) => {
          setValue(event.target.value)
          setFeedback(null)
        }}
        error={!amountResult.valid}
        helperText="Currency amount, at most two decimal places; maximum 1,000,000 per expense"
      />
      <ValidationStatus result={result} feedback={feedback} draftKey={draftKey} />
      <Button
        variant="contained"
        disabled={!result.valid}
        onClick={() => setFeedback({ key: draftKey, message: amountResult.message })}
      >
        Preview expense
      </Button>
    </Stack>
  )
}

const syntheticResults: Record<string, bigint> = {
  Alex: 80n,
  Sam: 40n,
  Jordan: -100n,
}
const syntheticShortage = 5n

function AdjustmentPattern() {
  const [player, setPlayer] = useState('')
  const [quantity, setQuantity] = useState('')
  const [reason, setReason] = useState('')
  const [preview, setPreview] = useState<{
    key: string
    player: string
    quantity: bigint
    before: bigint
    after: bigint
  } | null>(null)
  const [feedback, setFeedback] = useState<Feedback>(null)
  const draftKey = JSON.stringify([player, quantity, reason])
  const quantityResult = validateSignedPoints(quantity)
  const adjustment = quantityResult.valid ? BigInt(quantity.trim()) : 0n
  const before = syntheticResults[player]
  const directionValid =
    before !== undefined &&
    adjustment > 0n &&
    (before > 0n
      ? false
      : before < 0n && adjustment <= -before)
  const result: ValidationResult = !player
    ? { valid: false, message: 'Select a player.' }
    : !reason.trim()
      ? { valid: false, message: 'Enter a reason for the adjustment.' }
      : !quantityResult.valid
        ? quantityResult
        : !directionValid
          ? { valid: false, message: 'Enter a positive quantity no greater than the selected synthetic player’s current loss.' }
          : adjustment > syntheticShortage
            ? { valid: false, message: `The remaining synthetic shortage is ${syntheticShortage.toString()} points; reduce the allocation.` }
          : { valid: true, message: 'Adjustment is ready for review.' }
  const currentPreview = preview?.key === draftKey ? preview : null

  const clearDraftFeedback = () => {
    setFeedback(null)
    setPreview(null)
  }

  return (
    <Stack spacing={2}>
      <TextField
        select
        label="Player"
        value={player}
        onChange={(event) => {
          setPlayer(event.target.value)
          clearDraftFeedback()
        }}
        error={!player}
        helperText={!player ? 'Select the player receiving the adjustment.' : 'Synthetic player'}
      >
        <MenuItem value="Alex">Alex · +80 points</MenuItem>
        <MenuItem value="Sam">Sam · +40 points</MenuItem>
        <MenuItem value="Jordan">Jordan · −100 points</MenuItem>
      </TextField>
      <TextField
        label="Adjustment points"
        value={quantity}
        onChange={(event) => {
          setQuantity(event.target.value)
          clearDraftFeedback()
        }}
        error={!quantityResult.valid || (Boolean(quantity) && !directionValid)}
        helperText={`Synthetic shortage: ${syntheticShortage.toString()} points. The allocation cannot exceed the remaining discrepancy; the server derives direction.`}
      />
      <TextField
        label="Reason"
        value={reason}
        onChange={(event) => {
          setReason(event.target.value)
          clearDraftFeedback()
        }}
        error={!reason.trim()}
        helperText={!reason.trim() ? 'A reason is required.' : 'Synthetic reason'}
      />
      <ValidationStatus result={result} feedback={feedback} draftKey={draftKey} />
      <Button
        variant="outlined"
        disabled={!result.valid}
        onClick={() => {
          const delta = player === 'Jordan' ? adjustment : -adjustment
          setPreview({
            key: draftKey,
            player,
            quantity: delta,
            before,
            after: before + delta,
          })
          setFeedback({
            key: draftKey,
            message: 'Review the synthetic allocation and resulting balance before confirmation.',
          })
        }}
      >
        Preview adjustment
      </Button>
      {currentPreview && (
        <Paper variant="outlined" sx={{ p: 2 }} aria-label="Adjustment preview">
          <Typography>
            {currentPreview.player}: {currentPreview.quantity > 0n ? '+' : ''}
            {currentPreview.quantity.toString()} points
          </Typography>
          <Typography>
            Synthetic balance: {currentPreview.before.toString()} → {currentPreview.after.toString()} points
          </Typography>
          <Button
            variant="contained"
            onClick={() =>
              setFeedback({
                key: draftKey,
                message: 'Synthetic adjustment preview explicitly confirmed; no ledger entry was written.',
              })
            }
          >
            Confirm reviewed adjustment
          </Button>
        </Paper>
      )}
    </Stack>
  )
}

function isExplicitZero(value: string): boolean {
  return /^0+(?:\.0+)?$/.test(value.trim())
}

function SettlementPattern() {
  const [discrepancy, setDiscrepancy] = useState('0.5')
  const [dialogOpen, setDialogOpen] = useState(false)
  const [feedback, setFeedback] = useState<Feedback>(null)
  const resolved = isExplicitZero(discrepancy)
  const draftKey = discrepancy
  const result: ValidationResult = resolved
    ? { valid: true, message: 'Discrepancy resolved; settlement review is enabled.' }
    : { valid: false, message: 'Enter a complete numeric zero to resolve the discrepancy.' }

  return (
    <Stack spacing={2}>
      <TextField
        label="Outstanding chip discrepancy"
        value={discrepancy}
        onChange={(event) => {
          setDiscrepancy(event.target.value)
          setFeedback(null)
          setDialogOpen(false)
        }}
        error={!resolved}
        helperText="Settlement remains disabled until a complete numeric zero is entered"
      />
      <ValidationStatus result={result} feedback={feedback} draftKey={draftKey} />
      <Button
        variant="contained"
        disabled={!resolved}
        onClick={() => setDialogOpen(true)}
      >
        Review settlement
      </Button>
      <ConfirmDialog
        open={dialogOpen}
        title="Confirm synthetic settlement?"
        description="Preview and explicit confirmation only. No transfer or ledger state is changed."
        confirmLabel="Confirm settlement"
        onCancel={() => setDialogOpen(false)}
        onConfirm={() => {
          setFeedback({
            key: draftKey,
            message: 'Synthetic settlement preview confirmed.',
          })
          setDialogOpen(false)
        }}
      />
    </Stack>
  )
}

export function FinancialPatterns() {
  const [tab, setTab] = useState(0)
  const panels = [
    <BuyInPattern key="buy-in" />,
    <ReturnPattern key="return" />,
    <ExpensePattern key="expense" />,
    <AdjustmentPattern key="adjustment" />,
    <SettlementPattern key="settlement" />,
  ]

  return (
    <Grid container spacing={3}>
      <Grid size={12}>
        <StatusAlert tone="warning" title="Prototype only">
          These patterns demonstrate validation and confirmation UX. The server remains authoritative.
        </StatusAlert>
      </Grid>
      <Grid size={12}>
        <Paper sx={{ p: { xs: 2, md: 3 } }}>
          <Typography component="h2" variant="h2" sx={{ mb: 2 }}>
            Financial entry patterns
          </Typography>
          <Box sx={{ borderBottom: 1, borderColor: 'divider', mb: 3 }}>
            <Tabs
              value={tab}
              onChange={(_, value) => setTab(value)}
              variant="scrollable"
              scrollButtons="auto"
              aria-label="Financial entry pattern"
            >
              <Tab label="Buy-in" />
              <Tab label="Return" />
              <Tab label="Expense" />
              <Tab label="Adjustment" />
              <Tab label="Settlement" />
            </Tabs>
          </Box>
          {panels[tab]}
        </Paper>
      </Grid>
    </Grid>
  )
}
