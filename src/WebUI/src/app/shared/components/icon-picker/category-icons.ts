export const ICON_PREFIX = 'fa-';

export const iconLabel = (icon: string): string => icon.slice(ICON_PREFIX.length).replaceAll('-', ' ');

export interface CategoryIconGroup {
  title: string;
  icons: string[];
}

export const CATEGORY_ICON_GROUPS: CategoryIconGroup[] = [
  {
    title: 'Food',
    icons: [
      'fa-cart-shopping',
      'fa-basket-shopping',
      'fa-utensils',
      'fa-burger',
      'fa-pizza-slice',
      'fa-mug-hot',
      'fa-martini-glass-citrus',
      'fa-beer-mug-empty',
      'fa-wine-glass',
      'fa-cookie-bite',
      'fa-apple-whole',
      'fa-carrot',
      'fa-bread-slice',
      'fa-ice-cream'
    ]
  },
  {
    title: 'Home',
    icons: [
      'fa-house',
      'fa-couch',
      'fa-bolt',
      'fa-lightbulb',
      'fa-droplet',
      'fa-fire',
      'fa-wifi',
      'fa-phone',
      'fa-mobile-screen',
      'fa-tv',
      'fa-broom',
      'fa-wrench',
      'fa-screwdriver-wrench',
      'fa-file-invoice-dollar'
    ]
  },
  {
    title: 'Transport',
    icons: ['fa-car', 'fa-gas-pump', 'fa-bus', 'fa-train', 'fa-plane', 'fa-bicycle', 'fa-taxi', 'fa-truck']
  },
  {
    title: 'Health and care',
    icons: ['fa-heart-pulse', 'fa-pills', 'fa-stethoscope', 'fa-tooth', 'fa-spa', 'fa-dumbbell', 'fa-scissors']
  },
  {
    title: 'Life',
    icons: [
      'fa-graduation-cap',
      'fa-book',
      'fa-shirt',
      'fa-gift',
      'fa-cake-candles',
      'fa-paw',
      'fa-baby',
      'fa-futbol',
      'fa-gamepad',
      'fa-film',
      'fa-music',
      'fa-ticket',
      'fa-suitcase',
      'fa-umbrella-beach',
      'fa-champagne-glasses',
      'fa-hand-holding-heart',
      'fa-church',
      'fa-smoking'
    ]
  },
  {
    title: 'Money',
    icons: [
      'fa-piggy-bank',
      'fa-coins',
      'fa-money-bill-wave',
      'fa-credit-card',
      'fa-hand-holding-dollar',
      'fa-chart-line',
      'fa-sack-dollar',
      'fa-landmark',
      'fa-wallet',
      'fa-percent',
      'fa-receipt',
      'fa-shield-halved',
      'fa-repeat',
      'fa-rotate-left'
    ]
  },
  {
    title: 'Work and other',
    icons: [
      'fa-briefcase',
      'fa-laptop',
      'fa-user-graduate',
      'fa-store',
      'fa-bag-shopping',
      'fa-cart-flatbed',
      'fa-building',
      'fa-seedling',
      'fa-leaf',
      'fa-cloud',
      'fa-tag',
      'fa-star',
      'fa-circle-question',
      'fa-ellipsis'
    ]
  }
];
