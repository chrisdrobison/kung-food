Feature: Commenting on a recipe of a shared cookbook
  A household that may comment writes on a shared recipe, and the household that has the cookbook reads it on its own recipe and answers.

  Scenario: One household comments, the other reads it on its own recipe and answers
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "lentils" and the step "Simmer."
    When I open my cookbooks
    And I create a cookbook named "Weeknights"
    And I open my recipes
    And I open the recipe "Lentil soup"
    And I put the recipe in the cookbook "Weeknights"
    And I follow the cookbook "Weeknights" from the recipe
    And I make a link to share this cookbook to comment
    Given "Alex Rivera" is signed in on a second device
    When "Alex Rivera" opens the link on the second device
    And "Alex Rivera" adds the cookbook to "Alex Rivera's household" on the second device
    And "Alex Rivera" reads the recipe "Lentil soup" on the second device
    And "Alex Rivera" comments "Needs a little more salt." on the recipe on the second device
    And I open my recipes
    And I open the recipe "Lentil soup"
    Then I see the comment "Needs a little more salt." from "Alex Rivera" of "Alex Rivera's household"
    When I comment "Thank you, I will add some." on the recipe
    And "Alex Rivera" opens the recipe again to read the comments on the second device
    Then "Alex Rivera" on the second device sees the comment "Thank you, I will add some." from "Casey Cook" of "Casey Cook's household"
