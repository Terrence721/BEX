/**
 * SetRateLimitCount — determine quota count based on partner tier header.
 * X-Partner-Tier: bronze → 1000/min, silver → 5000/min, gold → 20000/min
 * Default: 1000/min (bronze) if header missing or unrecognized.
 */
const tier = (context.request.header['X-Partner-Tier'] || '').toLowerCase();

if (tier === 'gold') {
  context.setVariable('quota.GoldCount', '20000');
} else if (tier === 'silver') {
  context.setVariable('quota.SilverCount', '5000');
} else {
  // bronze or unrecognized → default to 1000/min
  context.setVariable('quota.BronzeCount', '1000');
}
