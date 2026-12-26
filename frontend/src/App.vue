<template>
  <header class="top">
    <RouterLink to="/" class="brand">Personal Parts Inventory</RouterLink>
    <nav>
      <RouterLink to="/">Dashboard</RouterLink>
      <RouterLink to="/parts">Parts</RouterLink>
      <RouterLink to="/scan">Scan</RouterLink>
      <RouterLink to="/projects">Projects</RouterLink>
      <RouterLink to="/assembly">Assembly</RouterLink>
      <RouterLink to="/finished">Finished</RouterLink>
      <RouterLink to="/sales">Sales</RouterLink>
      <RouterLink to="/spending">Spending</RouterLink>
      <RouterLink to="/balance">Balance</RouterLink>
      <RouterLink to="/settings">Settings</RouterLink>
    </nav>
  </header>
  <main>
    <!-- The key makes a new page for another part, even though it is the same kind of page. -->
    <RouterView :key="$route.path" />
  </main>
  <!-- TME's API terms ask for the first sentence word for word, and for a note on who owns the content. -->
  <footer class="muted">
    Data powered by TME.eu Data – no guarantee of data accuracy. TME, its subsidiaries or the manufacturers hold the
    rights to content imported from TME.
  </footer>
</template>
