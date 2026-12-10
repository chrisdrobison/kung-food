Feature: Taking recipes out
  A member can take their recipes with them: one recipe as a file other recipe apps can read, or the whole household as a zip.

  Scenario: A member downloads a recipe as a JSON-LD file
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "lentils" and the step "Simmer."
    When I open my recipes
    And I open the recipe "Lentil soup"
    And I download the recipe
    Then the file is named "lentil-soup.jsonld"
    And the file is a schema.org recipe named "Lentil soup" with the ingredient "lentils"

  Scenario: A member downloads everything as a zip
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "lentils" and the step "Simmer."
    When I open my account
    And I download everything
    Then the zip is named for today
    And the zip holds the recipe "Lentil soup" and a manifest counting 1 recipe

  Scenario: A member brings the downloaded zip back in and it adds nothing the household already has
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "lentils" and the step "Simmer."
    When I open my account
    And I download everything
    And I bring in the downloaded zip
    Then the archive summary says 0 recipes were added and 1 was already here

  Scenario: A member brings in a zip holding a recipe the household does not have
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "lentils" and the step "Simmer."
    When I open my account
    And I download everything
    And I bring in the downloaded zip with the recipe renamed "Red dal"
    Then the archive summary says 1 recipe was added and 0 was already here
    When I open my recipes
    Then my recipes list shows "Red dal" and "Lentil soup"

