// Silme gibi geri alınamaz işlemlerde onay sor: <form data-onay="… silinsin mi?">
document.addEventListener('submit', function (e) {
    const mesaj = e.target.getAttribute('data-onay');
    if (mesaj && !confirm(mesaj)) e.preventDefault();
});
