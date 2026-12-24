const REVIEW_REASONS: Record<string, string> = {
  'Bank.WaitingForPair': 'Waiting for the other side of this transfer between your own accounts.',
  'Bank.PairAmbiguous': 'Several transactions could be the other side of this transfer. Choose how to record it.',
  'Bank.TransferNeedsAccount':
    'Looks like a move between your own cards, but the other side is not known. Choose where it went.',
  'Bank.ContactNeedsChoice': 'This person has no default action. Choose how to record the transaction.',
  'Bank.RepaymentUnclear': 'An open debt with this person exists. Record this payment as its repayment or as a debt.'
};

export const reviewReasonText = (reason: string | null | undefined): string | null =>
  reason ? (REVIEW_REASONS[reason] ?? 'Choose how to record this transaction.') : null;
