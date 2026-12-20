export function isAtLimit({ actualSpent, limit }) {
  return limit > 0 && actualSpent === limit;
}

export function budgetStatusLabel(result) {
  switch (result.status?.toLowerCase()) {
    case 'exceeded': return 'Over limit';
    case 'warning': return isAtLimit(result) ? 'At limit' : 'Near limit';
    default: return 'On track';
  }
}
