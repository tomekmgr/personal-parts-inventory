<template>
  <header class="top">
    <RouterLink to="/parts" class="brand">Personal Parts Inventory</RouterLink>
    <RouterLink to="/settings">Settings</RouterLink>
  </header>
  <main>
    <RouterView />
  </main>
  <!-- TME's API terms ask for the first sentence word for word, and for a note on who owns the content. -->
  <footer class="muted">
    Data powered by TME.eu Data – no guarantee of data accuracy. TME, its subsidiaries or the manufacturers hold the
    rights to content imported from TME.
  </footer>
</template>
